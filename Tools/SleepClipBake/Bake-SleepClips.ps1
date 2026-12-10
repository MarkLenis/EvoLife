param([string]$ProjectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path)

$ErrorActionPreference = 'Stop'
$culture = [Globalization.CultureInfo]::InvariantCulture

function Read-FbxProperty([IO.BinaryReader]$reader) {
    $type = [char]$reader.ReadByte()
    switch -CaseSensitive ($type) {
        'Y' { return $reader.ReadInt16() }
        'C' { return ($reader.ReadByte() -ne 0) }
        'I' { return $reader.ReadInt32() }
        'F' { return $reader.ReadSingle() }
        'D' { return $reader.ReadDouble() }
        'L' { return $reader.ReadInt64() }
        'S' { $n = $reader.ReadInt32(); return [Text.Encoding]::UTF8.GetString($reader.ReadBytes($n)) }
        'R' { $n = $reader.ReadInt32(); [void]$reader.ReadBytes($n); return $null }
        { $_ -cin @('f', 'd', 'l', 'i', 'b', 'c') } {
            [void]$reader.ReadUInt32(); [void]$reader.ReadUInt32(); $size = $reader.ReadUInt32()
            [void]$reader.ReadBytes([int]$size)
            return $null
        }
        default { throw "Unsupported FBX property '$type'." }
    }
}

function Read-FbxNode([IO.BinaryReader]$reader) {
    $end = $reader.ReadUInt32(); $count = $reader.ReadUInt32(); [void]$reader.ReadUInt32(); $nameLength = $reader.ReadByte()
    if ($end -eq 0) { return $null }
    $name = [Text.Encoding]::UTF8.GetString($reader.ReadBytes($nameLength))
    $properties = @()
    for ($i = 0; $i -lt $count; $i++) { $properties += ,(Read-FbxProperty $reader) }
    $children = @()
    while ($reader.BaseStream.Position -lt $end) {
        $child = Read-FbxNode $reader
        if ($null -eq $child) { break }
        $children += ,$child
    }
    $reader.BaseStream.Position = $end
    return [pscustomobject]@{ Name = $name; Props = $properties; Children = $children }
}

function Clean-FbxName([string]$name) {
    $nul = $name.IndexOf([char]0)
    if ($nul -ge 0) { $name = $name.Substring(0, $nul) }
    return $name.Replace('Model::', '')
}

function Get-FbxVector($model, [string]$propertyName, [double[]]$fallback) {
    $p70 = $model.Children | Where-Object Name -eq 'Properties70' | Select-Object -First 1
    $property = $p70.Children | Where-Object { $_.Name -eq 'P' -and $_.Props[0] -eq $propertyName } | Select-Object -First 1
    if ($null -eq $property) { return $fallback }
    return [double[]]@($property.Props[($property.Props.Count - 3)..($property.Props.Count - 1)] | ForEach-Object { [double]$_ })
}

function Read-TargetRig([string]$path) {
    $stream = [IO.File]::OpenRead($path)
    $reader = [IO.BinaryReader]::new($stream)
    try {
        [void]$reader.ReadBytes(23); [void]$reader.ReadUInt32()
        $roots = @()
        while ($stream.Position -lt $stream.Length) {
            $node = Read-FbxNode $reader
            if ($null -eq $node) { break }
            $roots += ,$node
        }
        $objects = $roots | Where-Object Name -eq 'Objects'
        $models = @{}
        foreach ($model in $objects.Children | Where-Object Name -eq 'Model') { $models[[int64]$model.Props[0]] = $model }
        $modelParent = @{}
        $connections = $roots | Where-Object Name -eq 'Connections'
        foreach ($connection in $connections.Children | Where-Object Name -eq 'C') {
            if ($connection.Props[0] -ne 'OO') { continue }
            $child = [int64]$connection.Props[1]; $parent = [int64]$connection.Props[2]
            if ($models.ContainsKey($child) -and $models.ContainsKey($parent)) { $modelParent[$child] = $parent }
        }
        $bones = @{}
        foreach ($entry in $models.GetEnumerator()) {
            $id = [int64]$entry.Key; $model = $entry.Value; $name = Clean-FbxName ([string]$model.Props[1])
            $bones[$name] = [pscustomobject]@{
                Id = $id; Name = $name; ParentId = if ($modelParent.ContainsKey($id)) { [int64]$modelParent[$id] } else { 0L }
                Position = Get-FbxVector $model 'Lcl Translation' ([double[]]@(0, 0, 0))
                Euler = Get-FbxVector $model 'Lcl Rotation' ([double[]]@(0, 0, 0))
            }
        }
        $byId = @{}; foreach ($bone in $bones.Values) { $byId[$bone.Id] = $bone }
        foreach ($bone in $bones.Values) {
            $parts = [Collections.Generic.List[string]]::new(); $cursor = $bone
            while ($null -ne $cursor) {
                $parts.Insert(0, $cursor.Name)
                $cursor = if ($byId.ContainsKey($cursor.ParentId)) { $byId[$cursor.ParentId] } else { $null }
            }
            $bone | Add-Member -NotePropertyName Path -NotePropertyValue ($parts -join '/')
            $bone | Add-Member -NotePropertyName Depth -NotePropertyValue $parts.Count
        }
        return [pscustomobject]@{ Bones = $bones; ById = $byId }
    }
    finally { $reader.Dispose(); $stream.Dispose() }
}

function Q([double]$x, [double]$y, [double]$z, [double]$w) { [pscustomobject]@{ x = $x; y = $y; z = $z; w = $w } }
function Q-Mul($a, $b) {
    Q ($a.w*$b.x + $a.x*$b.w + $a.y*$b.z - $a.z*$b.y) `
      ($a.w*$b.y - $a.x*$b.z + $a.y*$b.w + $a.z*$b.x) `
      ($a.w*$b.z + $a.x*$b.y - $a.y*$b.x + $a.z*$b.w) `
      ($a.w*$b.w - $a.x*$b.x - $a.y*$b.y - $a.z*$b.z)
}
function Q-Inv($q) { Q (-$q.x) (-$q.y) (-$q.z) $q.w }
function Q-Norm($q) { $m = [Math]::Sqrt($q.x*$q.x+$q.y*$q.y+$q.z*$q.z+$q.w*$q.w); Q ($q.x/$m) ($q.y/$m) ($q.z/$m) ($q.w/$m) }
function Q-Axis([double]$x, [double]$y, [double]$z, [double]$degrees) { $r=$degrees*[Math]::PI/360; $s=[Math]::Sin($r); Q ($x*$s) ($y*$s) ($z*$s) ([Math]::Cos($r)) }
function Q-Euler([double[]]$e) { Q-Norm (Q-Mul (Q-Mul (Q-Axis 0 0 1 $e[2]) (Q-Axis 0 1 0 $e[1])) (Q-Axis 1 0 0 $e[0])) }
function Q-Rot($q, $v) {
    [double]$ux=$q.x; [double]$uy=$q.y; [double]$uz=$q.z; [double]$s=$q.w
    [double]$vx=$v[0]; [double]$vy=$v[1]; [double]$vz=$v[2]
    [double]$dot=$ux*$vx+$uy*$vy+$uz*$vz
    [double]$uu=$ux*$ux+$uy*$uy+$uz*$uz
    [double]$cx=$uy*$vz-$uz*$vy; [double]$cy=$uz*$vx-$ux*$vz; [double]$cz=$ux*$vy-$uy*$vx
    $out=[double[]]::new(3)
    $out[0]=2*$dot*$ux+($s*$s-$uu)*$vx+2*$s*$cx
    $out[1]=2*$dot*$uy+($s*$s-$uu)*$vy+2*$s*$cy
    $out[2]=2*$dot*$uz+($s*$s-$uu)*$vz+2*$s*$cz
    return ,$out
}

function Read-Glb([string]$path) {
    $bytes = [IO.File]::ReadAllBytes($path)
    if ([Text.Encoding]::ASCII.GetString($bytes, 0, 4) -ne 'glTF') { throw 'Invalid GLB source.' }
    $jsonLength = [BitConverter]::ToUInt32($bytes, 12)
    $json = [Text.Encoding]::UTF8.GetString($bytes, 20, $jsonLength).Trim([char]0, [char]32) | ConvertFrom-Json
    $binStart = 20 + $jsonLength + 8
    return [pscustomobject]@{ Bytes = $bytes; Json = $json; BinStart = $binStart }
}

function Read-Accessor($glb, [int]$index) {
    $accessor = $glb.Json.accessors[$index]; $view = $glb.Json.bufferViews[$accessor.bufferView]
    $components = @{ SCALAR = 1; VEC2 = 2; VEC3 = 3; VEC4 = 4 }[[string]$accessor.type]
    if ($accessor.componentType -ne 5126) { throw 'Sleep source accessor is not FLOAT.' }
    $base = $glb.BinStart + [int]$view.byteOffset + [int]$accessor.byteOffset
    $stride = if ($null -ne $view.byteStride) { [int]$view.byteStride } else { $components * 4 }
    $result = @()
    for ($row = 0; $row -lt $accessor.count; $row++) {
        $values = [double[]]::new($components)
        for ($column = 0; $column -lt $components; $column++) { $values[$column] = [BitConverter]::ToSingle($glb.Bytes, $base + $row*$stride + $column*4) }
        $result += ,$values
    }
    return ,$result
}

function Get-SourceAnimation($glb) {
    $animation = $glb.Json.animations | Where-Object name -eq 'sleep' | Select-Object -First 1
    if ($null -eq $animation) { throw 'Source GLB has no sleep animation.' }
    $tracks = @{}; $times = $null
    foreach ($channel in $animation.channels) {
        $sampler = $animation.samplers[$channel.sampler]; $nodeName = [string]$glb.Json.nodes[$channel.target.node].name
        $candidateTimes = Read-Accessor $glb $sampler.input
        if ($null -eq $times -or $candidateTimes.Count -gt $times.Count) { $times = $candidateTimes }
        if (-not $tracks.ContainsKey($nodeName)) { $tracks[$nodeName] = @{} }
        $tracks[$nodeName][[string]$channel.target.path] = Read-Accessor $glb $sampler.output
    }
    return [pscustomobject]@{ Animation = $animation; Tracks = $tracks; Times = [double[]]@($times | ForEach-Object { $_[0] }) }
}

# Both rigs are Blender armatures exported with the same internal convention
# (+X right, -Y forward, +Z up); only their root objects carry the -90 X export
# conversion. Neutralising those roots puts source and target in one shared
# space so motion can be transferred as a world-space delta. That matters
# because the two skeletons disagree about local bone axes -- the target
# interposes FrontShoulder/BackShoulder bones sitting ~100 degrees off the
# source's rest frame -- so a source-local delta applied to a target local
# rotation swings the leg around the wrong axis and splays it out sideways.
function Get-SourceWorldRotations($glb, $source, [int]$keyIndex) {
    $local = @{}; $parent = @{}
    for ($i = 0; $i -lt $glb.Json.nodes.Count; $i++) {
        $node = $glb.Json.nodes[$i]; $name = [string]$node.name
        $r = if ($null -ne $node.rotation) { Q $node.rotation[0] $node.rotation[1] $node.rotation[2] $node.rotation[3] } else { Q 0 0 0 1 }
        if ($source.Tracks.ContainsKey($name) -and $source.Tracks[$name].ContainsKey('rotation')) {
            $trackValues = $source.Tracks[$name]['rotation']
            $v = $trackValues[[Math]::Min($keyIndex, $trackValues.Count - 1)]; $r = Q $v[0] $v[1] $v[2] $v[3]
        }
        $local[$i] = Q-Norm $r
        if ($null -ne $node.children) { foreach ($child in $node.children) { $parent[[int]$child] = $i } }
    }
    $world = @{}
    function Resolve-SourceWorld([int]$index) {
        if ($world.ContainsKey($index)) { return $world[$index] }
        $name = [string]$glb.Json.nodes[$index].name
        # 'Rig' and 'root' hold the glTF axis conversion, never animation.
        if ($name -eq 'Rig' -or $name -eq 'root' -or -not $parent.ContainsKey($index)) {
            $world[$index] = Q 0 0 0 1
        }
        else {
            $world[$index] = Q-Norm (Q-Mul (Resolve-SourceWorld $parent[$index]) $local[$index])
        }
        return $world[$index]
    }
    for ($i = 0; $i -lt $glb.Json.nodes.Count; $i++) { [void](Resolve-SourceWorld $i) }
    return $world
}

function Build-TargetRest($rig) {
    $local = @{}; foreach ($bone in $rig.Bones.Values) { $local[$bone.Id] = Q-Euler $bone.Euler }
    $world = @{}; $worldPosition = @{}
    function Resolve-TargetRest([int64]$id) {
        if ($world.ContainsKey($id)) { return $world[$id] }
        $bone = $rig.ById[$id]
        if ($rig.ById.ContainsKey($bone.ParentId)) {
            $parentWorld = Resolve-TargetRest $bone.ParentId
            $parentPosition = $worldPosition[$bone.ParentId]
            $offset = Q-Rot $parentWorld $bone.Position
            $world[$id] = Q-Norm (Q-Mul $parentWorld $local[$id])
            $worldPosition[$id] = [double[]]@(
                ($parentPosition[0] + $offset[0]), ($parentPosition[1] + $offset[1]), ($parentPosition[2] + $offset[2]))
        }
        else {
            # AnimalArmature only carries the FBX axis conversion; dropping it puts
            # the target in the same raw armature space the source is read in.
            $world[$id] = Q 0 0 0 1
            $worldPosition[$id] = [double[]]@(0, 0, 0)
        }
        return $world[$id]
    }
    foreach ($bone in $rig.Bones.Values) { [void](Resolve-TargetRest $bone.Id) }
    return [pscustomobject]@{ Local = $local; World = $world; WorldPosition = $worldPosition }
}

$script:BoneMap = [ordered]@{
    'torso'='Body'; 'chest'='Torso2'; 'neck'='Neck2'; 'head'='Head'
    'leg.upper.F.L'='FrontUpperLeg.L'; 'leg.lower.F.L'='FrontLowerLeg.L'
    'leg.upper.F.R'='FrontUpperLeg.R'; 'leg.lower.F.R'='FrontLowerLeg.R'
    'leg.upper.B.L'='BackUpperLeg.L'; 'leg.lower.B.L'='BackLowerLeg.L'
    'leg.upper.B.R'='BackUpperLeg.R'; 'leg.lower.B.R'='BackLowerLeg.R'
    'tail'='Tail1'; 'tail.01'='Tail2'
}

# Hooves and paws hang off IK target bones parented to the armature root, not off
# the leg chain, so no rotation curve can carry them along when the legs fold:
# left alone they stay planted in the standing pose while the folded legs walk
# away from them, stretching the skin into spider legs. Each foot is instead
# re-anchored onto the ankle its leg actually ends at, reproducing the
# ankle-to-foot offset the rest pose already holds.
$script:FootAnchors = @(
    @{ Ik = 'IKFrontLeg.L'; Upper = 'FrontUpperLeg.L'; Lower = 'FrontLowerLeg.L'; Ankle = 'FrontLowerLeg.L_end'; Tip = 'FF.L_end' }
    @{ Ik = 'IKFrontLeg.R'; Upper = 'FrontUpperLeg.R'; Lower = 'FrontLowerLeg.R'; Ankle = 'FrontLowerLeg.R_end'; Tip = 'FF.R_end' }
    @{ Ik = 'IKBackLeg.L';  Upper = 'BackUpperLeg.L';  Lower = 'BackLowerLeg.L';  Ankle = 'BackLowerLeg.L_end';  Tip = 'FFB.L_end' }
    @{ Ik = 'IKBackLeg.R';  Upper = 'BackUpperLeg.R';  Lower = 'BackLowerLeg.R';  Ankle = 'BackLowerLeg.R_end';  Tip = 'FFB.R_end' }
)

# One world-space delta per mapped bone, measured from the source's own standing
# frame. Deltas rather than poses, so a target bone keeps its own rest identity.
function Get-SourceDeltas($glb, $source) {
    $sourceIndex = @{}; for ($i = 0; $i -lt $glb.Json.nodes.Count; $i++) { $sourceIndex[[string]$glb.Json.nodes[$i].name] = $i }
    $sourceRest = Get-SourceWorldRotations $glb $source 0
    # The source's torso sits directly on the neutralised root, so its translation
    # track is its height above the ground the source stands on.
    $torso = $source.Tracks['torso']['translation']
    $frames = @()
    for ($key = 0; $key -lt $source.Times.Count; $key++) {
        $sourceWorld = Get-SourceWorldRotations $glb $source $key
        $delta = @{}
        foreach ($entry in $script:BoneMap.GetEnumerator()) {
            if (-not $sourceIndex.ContainsKey($entry.Key)) { continue }
            $si = $sourceIndex[$entry.Key]
            $delta[$entry.Value] = Q-Norm (Q-Mul $sourceWorld[$si] (Q-Inv $sourceRest[$si]))
        }
        $frames += ,[pscustomobject]@{ Delta = $delta; TorsoRatio = ($torso[$key][2] / $torso[0][2]) }
    }
    return ,$frames
}

# Scales a rotation's angle about its own axis, leaving the axis alone.
function Q-Scale($q, [double]$scale) {
    $q = Q-Norm $q
    if ($q.w -lt 0) { $q = Q (-$q.x) (-$q.y) (-$q.z) (-$q.w) }
    $axisLength = [Math]::Sqrt($q.x*$q.x + $q.y*$q.y + $q.z*$q.z)
    if ($axisLength -lt 1e-9) { return Q 0 0 0 1 }
    $half = [Math]::Acos([Math]::Max(-1.0, [Math]::Min(1.0, $q.w))) * $scale
    $sine = [Math]::Sin($half) / $axisLength
    return Q ($q.x * $sine) ($q.y * $sine) ($q.z * $sine) ([Math]::Cos($half))
}

# Poses the whole skeleton for one frame: mapped bones take their scaled source
# delta, everything else holds its rest pose, and the four IK foot bones are
# re-anchored onto the ankles they belong to.
function Resolve-Skeleton($rig, $rest, $delta, $legScale, [double]$bodyLift) {
    $body = $rig.Bones['Body']
    $bodyLocal = [double[]]@(
        [double]$body.Position[0], [double]$body.Position[1], ([double]$body.Position[2] + $bodyLift))
    $world = @{}; $position = @{}; $curves = @{}
    foreach ($bone in ($rig.Bones.Values | Sort-Object Depth)) {
        if (-not $rig.ById.ContainsKey($bone.ParentId)) {
            # The export-conversion roots are neutralised so posed and rest
            # orientations stay directly comparable.
            $world[$bone.Id] = Q 0 0 0 1; $position[$bone.Id] = [double[]]@(0, 0, 0); continue
        }
        $parentWorld = $world[$bone.ParentId]; $parentPosition = $position[$bone.ParentId]
        if ($delta.ContainsKey($bone.Name)) {
            $swing = $delta[$bone.Name]
            if ($legScale.ContainsKey($bone.Name)) { $swing = Q-Scale $swing $legScale[$bone.Name] }
            $desired = Q-Norm (Q-Mul $swing $rest.World[$bone.Id])
            $localRotation = Q-Norm (Q-Mul (Q-Inv $parentWorld) $desired)
            $curves[$bone.Name] = $localRotation
        }
        else {
            $localRotation = $rest.Local[$bone.Id]
        }
        $world[$bone.Id] = Q-Norm (Q-Mul $parentWorld $localRotation)
        $translation = if ($bone.Name -eq 'Body') { $bodyLocal } else { $bone.Position }
        $offset = Q-Rot $parentWorld $translation
        $position[$bone.Id] = [double[]]@(
            ($parentPosition[0] + $offset[0]), ($parentPosition[1] + $offset[1]), ($parentPosition[2] + $offset[2]))
    }

    $feet = @{}
    foreach ($anchor in $script:FootAnchors) {
        $ik = $rig.Bones[$anchor.Ik]; $lower = $rig.Bones[$anchor.Lower]; $ankle = $rig.Bones[$anchor.Ankle]
        # The IK bone's parent is the neutralised armature root, so its posed local
        # transform is just the ankle position and the lower leg's accumulated swing.
        $swing = Q-Norm (Q-Mul $world[$lower.Id] (Q-Inv $rest.World[$lower.Id]))
        $anklePosition = $position[$ankle.Id]
        $feet[$anchor.Ik] = [pscustomobject]@{
            Position = [double[]]@($anklePosition[0], $anklePosition[1], $anklePosition[2])
            Rotation = Q-Norm (Q-Mul $swing $rest.World[$ik.Id])
        }
        $position[$ik.Id] = $feet[$anchor.Ik].Position
        $world[$ik.Id] = $feet[$anchor.Ik].Rotation
        foreach ($descendant in ($rig.Bones.Values | Where-Object { $_.Path.StartsWith($ik.Path + '/') } | Sort-Object Depth)) {
            $parentWorld = $world[$descendant.ParentId]; $parentPosition = $position[$descendant.ParentId]
            $offset = Q-Rot $parentWorld $descendant.Position
            $position[$descendant.Id] = [double[]]@(
                ($parentPosition[0] + $offset[0]), ($parentPosition[1] + $offset[1]), ($parentPosition[2] + $offset[2]))
            $world[$descendant.Id] = Q-Norm (Q-Mul $parentWorld (Q-Euler $descendant.Euler))
        }
    }
    return [pscustomobject]@{ Curves = $curves; World = $world; Position = $position; BodyLocal = $bodyLocal; Feet = $feet }
}

# Height of one foot tip if that leg's fold were scaled by $scale. Only the four
# bones below the shoulder move, so the scan below stays cheap.
function Get-FootHeight($rig, $rest, $skeleton, $anchor, $delta, [double]$scale) {
    $upper = $rig.Bones[$anchor.Upper]; $lower = $rig.Bones[$anchor.Lower]; $ankle = $rig.Bones[$anchor.Ankle]
    $shoulder = $rig.ById[$upper.ParentId]
    $shoulderWorld = $skeleton.World[$shoulder.Id]; $shoulderPosition = $skeleton.Position[$shoulder.Id]
    $upperWorld = Q-Norm (Q-Mul (Q-Scale $delta[$upper.Name] $scale) $rest.World[$upper.Id])
    $offset = Q-Rot $shoulderWorld $upper.Position
    $upperPosition = [double[]]@(
        ($shoulderPosition[0] + $offset[0]), ($shoulderPosition[1] + $offset[1]), ($shoulderPosition[2] + $offset[2]))
    $lowerWorld = Q-Norm (Q-Mul (Q-Scale $delta[$lower.Name] $scale) $rest.World[$lower.Id])
    $offset = Q-Rot $upperWorld $lower.Position
    $lowerPosition = [double[]]@(
        ($upperPosition[0] + $offset[0]), ($upperPosition[1] + $offset[1]), ($upperPosition[2] + $offset[2]))
    $offset = Q-Rot $lowerWorld $ankle.Position
    $anklePosition = [double[]]@(
        ($lowerPosition[0] + $offset[0]), ($lowerPosition[1] + $offset[1]), ($lowerPosition[2] + $offset[2]))
    $swing = Q-Norm (Q-Mul $lowerWorld (Q-Inv $rest.World[$lower.Id]))
    $restAnkle = $rest.WorldPosition[$ankle.Id]; $restTip = $rest.WorldPosition[$rig.Bones[$anchor.Tip].Id]
    $tipOffset = Q-Rot $swing ([double[]]@(
        ($restTip[0] - $restAnkle[0]), ($restTip[1] - $restAnkle[1]), ($restTip[2] - $restAnkle[2])))
    return $anklePosition[2] + $tipOffset[2]
}

# Two things set the pose. The body drops by the same fraction of its own standing
# torso height that the source's torso drops, which transfers the bed-down without
# assuming the two animals are the same size. Then each leg's fold is scaled until
# that leg's own foot tip reaches the ground -- the source keeps all four feet
# planted throughout, and solving per leg fits the motion to whatever proportions
# the rig has instead of needing a hand-tuned per-species leg amplitude.
function Solve-Pose($rig, $rest, $frame) {
    $torsoRestHeight = $rest.WorldPosition[$rig.Bones['Torso2'].Id][2]
    $lift = $torsoRestHeight * ($frame.TorsoRatio - 1.0)
    $delta = $frame.Delta

    # The shoulders each leg hangs from are unaffected by leg scaling, so one pass
    # over the unscaled skeleton is all the planting solve needs.
    $legScale = @{}
    $skeleton = Resolve-Skeleton $rig $rest $delta $legScale $lift
    foreach ($anchor in $script:FootAnchors) {
        $best = 1.0; $bestError = [double]::PositiveInfinity
        for ($coarse = 0; $coarse -le 30; $coarse++) {
            $scale = 0.1 * $coarse
            $error = [Math]::Abs((Get-FootHeight $rig $rest $skeleton $anchor $delta $scale))
            if ($error -lt $bestError) { $bestError = $error; $best = $scale }
        }
        for ($fine = -9; $fine -le 9; $fine++) {
            $scale = $best + 0.01 * $fine
            if ($scale -lt 0) { continue }
            $error = [Math]::Abs((Get-FootHeight $rig $rest $skeleton $anchor $delta $scale))
            if ($error -lt $bestError) { $bestError = $error; $best = $scale }
        }
        $legScale[$anchor.Upper] = $best
        $legScale[$anchor.Lower] = $best
    }

    # Nothing load-bearing may end up under the ground. Head, ears and tail are
    # excluded: laying the head down is part of the pose, not a rig error.
    $skeleton = Resolve-Skeleton $rig $rest $delta $legScale $lift
    $lowest = 0.0
    foreach ($bone in $rig.Bones.Values) {
        if (-not $rig.ById.ContainsKey($bone.ParentId)) { continue }
        if ($bone.Name -like 'PoleTarget*' -or $bone.Name -like 'Ear*' -or $bone.Name -like 'Tail*') { continue }
        if ($bone.Name -like 'Neck*' -or $bone.Name -like 'Head*') { continue }
        if ($skeleton.Position[$bone.Id][2] -lt $lowest) { $lowest = $skeleton.Position[$bone.Id][2] }
    }
    if ($lowest -lt 0) { $skeleton = Resolve-Skeleton $rig $rest $delta $legScale ($lift - $lowest) }

    $rotations = @{}
    foreach ($name in $skeleton.Curves.Keys) { $rotations[$name] = $skeleton.Curves[$name] }
    $positions = @{ 'Body' = $skeleton.BodyLocal }
    foreach ($anchor in $script:FootAnchors) {
        $rotations[$anchor.Ik] = $skeleton.Feet[$anchor.Ik].Rotation
        $positions[$anchor.Ik] = $skeleton.Feet[$anchor.Ik].Position
    }
    return [pscustomobject]@{ Rotations = $rotations; Positions = $positions }
}

# Plain decimal, never exponent form: cancellation noise like 1.1E-16 would other-
# wise reach the YAML, and these are read back as float32 regardless.
function F([double]$value) {
    if ([Math]::Abs($value) -lt 1e-7) { return '0' }
    return $value.ToString('0.#########', $culture)
}
function Curve-Key([double]$time, $q) {
$key = @"
      - serializedVersion: 3
        time: $(F $time)
        value: {x: $(F $q.x), y: $(F $q.y), z: $(F $q.z), w: $(F $q.w)}
        inSlope: {x: 0, y: 0, z: 0, w: 0}
        outSlope: {x: 0, y: 0, z: 0, w: 0}
        tangentMode: 0
        weightedMode: 0
        inWeight: {x: 0.33333334, y: 0.33333334, z: 0.33333334, w: 0.33333334}
        outWeight: {x: 0.33333334, y: 0.33333334, z: 0.33333334, w: 0.33333334}
"@
    return $key + "`n"
}

function Get-Crc32([string]$text) {
    [uint32]$crc=[uint32]::MaxValue; [uint32]$poly=[Convert]::ToUInt32('EDB88320',16)
    foreach($byte in [Text.Encoding]::UTF8.GetBytes($text)) {
        $crc=[uint32]($crc -bxor [uint32]$byte)
        for($i=0;$i -lt 8;$i++) { $crc = if(($crc -band [uint32]1) -ne 0){[uint32](($crc -shr 1) -bxor $poly)}else{[uint32]($crc -shr 1)} }
    }
    return [uint32]($crc -bxor [uint32]::MaxValue)
}

# All pose maths above runs in the FBX's own right-handed armature space. Unity's
# FBX import mirrors X and converts file units to metres -- the armature root takes
# a matching 100x scale -- so a bone's local position in the imported rig is
# (-x, y, z) / 100 of the FBX value. Rotations need no conversion: the same
# quaternion components read in Unity's left-handed frame already describe the
# mirrored rotation, which is why only position curves are converted here. Writing
# raw FBX-space positions instead flings the IK feet about a hundred metres out and
# drags the leg mesh after them.
$script:UnityUnitsPerFbxUnit = 0.01

function To-UnityPosition($v) {
    return [double[]]@(
        (-[double]$v[0] * $script:UnityUnitsPerFbxUnit),
        ([double]$v[1] * $script:UnityUnitsPerFbxUnit),
        ([double]$v[2] * $script:UnityUnitsPerFbxUnit))
}

function Position-Key([double]$time, $v) {
$key = @"
      - serializedVersion: 3
        time: $(F $time)
        value: {x: $(F $v[0]), y: $(F $v[1]), z: $(F $v[2])}
        inSlope: {x: 0, y: 0, z: 0}
        outSlope: {x: 0, y: 0, z: 0}
        tangentMode: 0
        weightedMode: 0
        inWeight: {x: 0.33333334, y: 0.33333334, z: 0.33333334}
        outWeight: {x: 0.33333334, y: 0.33333334, z: 0.33333334}
"@
    return $key + "`n"
}

function Binding-Entry([string]$bonePath, [int]$attribute) {
    return "    - serializedVersion: 2`n      path: $(Get-Crc32 $bonePath)`n      attribute: $attribute`n      script: {fileID: 0}`n      typeID: 4`n      customType: 0`n      isPPtrCurve: 0`n      isIntCurve: 0`n      isSerializeReferenceCurve: 0`n      metaData: 0`n"
}

function Write-Clip(
    [string]$path,
    [string]$name,
    $rig,
    $poses,
    [double]$duration,
    [bool]$hold,
    [double]$proneBodyDrop,
    [ValidateSet('Down', 'Hold', 'Wake')][string]$pronePhase) {
    # SleepLoop keeps the planted prone pose but gives the body a tiny, slow rise
    # and fall. Moving only Body (not the armature root or the IK feet) reads as
    # breathing without sliding the animal or unplanting its paws/hooves.
    $rotationBones = @($poses[0].Rotations.Keys | Sort-Object)
    $positionBones = @($poses[0].Positions.Keys | Sort-Object)
    $keyCount = if ($hold) { 5 } else { $poses.Count }
    $breathOffsets = [double[]]@(0, 0.000055, 0, -0.000018, 0)
    $rotationYaml = ''
    foreach ($boneName in $rotationBones) {
        $rotationYaml += "  - curve:`n      serializedVersion: 2`n      m_Curve:`n"
        for ($i = 0; $i -lt $keyCount; $i++) {
            $pose = if ($hold) { $poses[-1] } else { $poses[$i] }
            $time = $duration * $i / ($keyCount - 1)
            $rotationYaml += Curve-Key $time $pose.Rotations[$boneName]
        }
        $rotationYaml += "      m_PreInfinity: 2`n      m_PostInfinity: 2`n      m_RotationOrder: 4`n    path: $($rig.Bones[$boneName].Path)`n"
    }
    $positionYaml = ''
    foreach ($boneName in $positionBones) {
        $positionYaml += "  - curve:`n      serializedVersion: 2`n      m_Curve:`n"
        for ($i = 0; $i -lt $keyCount; $i++) {
            $pose = if ($hold) { $poses[-1] } else { $poses[$i] }
            $time = $duration * $i / ($keyCount - 1)
            $position = To-UnityPosition $pose.Positions[$boneName]
            if ($boneName -eq 'Body') {
                $phaseWeight = if ($pronePhase -eq 'Down') { $i / [double]($keyCount - 1) }
                    elseif ($pronePhase -eq 'Wake') { 1.0 - $i / [double]($keyCount - 1) }
                    else { 1.0 }
                $position[2] -= $proneBodyDrop * $phaseWeight
                if ($hold) { $position[2] += $breathOffsets[$i] }
            }
            $positionYaml += Position-Key $time $position
        }
        $positionYaml += "      m_PreInfinity: 2`n      m_PostInfinity: 2`n      m_RotationOrder: 4`n    path: $($rig.Bones[$boneName].Path)`n"
    }
    # Unity matches genericBindings to curves in field order: rotations, then positions.
    $bindings = ''
    foreach ($boneName in $rotationBones) { $bindings += Binding-Entry $rig.Bones[$boneName].Path 2 }
    foreach ($boneName in $positionBones) { $bindings += Binding-Entry $rig.Bones[$boneName].Path 1 }
    $loop = if ($hold) { 1 } else { 0 }
    $yaml = @"
%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!74 &7400000
AnimationClip:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: $name
  serializedVersion: 8
  m_Legacy: 0
  m_Compressed: 0
  m_UseHighQualityCurve: 1
  m_RotationCurves:
$rotationYaml  m_CompressedRotationCurves: []
  m_EulerCurves: []
  m_PositionCurves:
$positionYaml  m_ScaleCurves: []
  m_FloatCurves: []
  m_PPtrCurves: []
  m_SampleRate: 30
  m_WrapMode: 0
  m_Bounds:
    m_Center: {x: 0, y: 0, z: 0}
    m_Extent: {x: 0, y: 0, z: 0}
  m_ClipBindingConstant:
    genericBindings:
$bindings    pptrCurveMapping: []
  m_AnimationClipSettings:
    serializedVersion: 2
    m_AdditiveReferencePoseClip: {fileID: 0}
    m_AdditiveReferencePoseTime: 0
    m_StartTime: 0
    m_StopTime: $(F $duration)
    m_OrientationOffsetY: 0
    m_Level: 0
    m_CycleOffset: 0
    m_HasAdditiveReferencePose: 0
    m_LoopTime: $loop
    m_LoopBlend: $loop
    m_LoopBlendOrientation: 0
    m_LoopBlendPositionY: 0
    m_LoopBlendPositionXZ: 0
    m_KeepOriginalOrientation: 1
    m_KeepOriginalPositionY: 1
    m_KeepOriginalPositionXZ: 1
    m_HeightFromFeet: 0
    m_Mirror: 0
  m_EditorCurves: []
  m_EulerEditorCurves: []
  m_HasGenericRootTransform: 0
  m_HasMotionFloatCurves: 0
  m_Events: []
"@
    [IO.File]::WriteAllText($path, $yaml.Replace("`r`n","`n"), [Text.UTF8Encoding]::new($false))
}

$sourcePath = Join-Path $ProjectRoot 'Assets/EvoLife/ThirdParty/SleepClips/M3WolfSleepSource.glb'
$glb = Read-Glb $sourcePath
$script:Source = Get-SourceAnimation $glb
$animationDir = Join-Path $ProjectRoot 'Assets/EvoLife/Animations/Imported'
$rigSpecs = @(
    @{ Name = 'Deer'; Path = 'Assets/EvoLife/ThirdParty/Quaternius/UltimateAnimatedAnimalPack/FBX/Deer.fbx'; Down = 0.9; Wake = 0.8; ProneDrop = 0.0135 }
    @{ Name = 'Wolf'; Path = 'Assets/EvoLife/ThirdParty/Quaternius/UltimateAnimatedAnimalPack/FBX/Wolf.fbx'; Down = 0.8; Wake = 0.7; ProneDrop = 0.0140 }
)
foreach ($spec in $rigSpecs) {
    $rig = Read-TargetRig (Join-Path $ProjectRoot $spec.Path)
    $rest = Build-TargetRest $rig
    $poses = @()
    foreach ($frame in (Get-SourceDeltas $glb $script:Source)) { $poses += ,(Solve-Pose $rig $rest $frame) }
    # Source key 0 stands, the bed-down settles by key 7, and the get-up runs from key 20.
    $lieDownPoses = @($poses[0..7])
    $holdPoses = @($poses[7])
    $wakePoses = @($poses[20..26])
    Write-Clip (Join-Path $animationDir "$($spec.Name)_LieDown.anim") "$($spec.Name)_LieDown" $rig $lieDownPoses $spec.Down $false $spec.ProneDrop 'Down'
    Write-Clip (Join-Path $animationDir "$($spec.Name)_SleepLoop.anim") "$($spec.Name)_SleepLoop" $rig $holdPoses 4.0 $true $spec.ProneDrop 'Hold'
    Write-Clip (Join-Path $animationDir "$($spec.Name)_Wake.anim") "$($spec.Name)_Wake" $rig $wakePoses $spec.Wake $false $spec.ProneDrop 'Wake'
}

Write-Output 'Baked deer and wolf sleep clips without root or scale curves.'
