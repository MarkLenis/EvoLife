using UnityEngine;
using EvoLife.AI;
using EvoLife.Common;
using EvoLife.Creatures;

namespace EvoLife.Presentation
{
    /// <summary>Keyboard-selectable overview, free, animal, herd and hunt cameras.</summary>
    public sealed class EcosystemCameraDirector : MonoBehaviour, IDemoCameraCommands
    {
        public enum CameraMode { Overview, FreeFlight, AnimalFollow, HerdFollow, CinematicHunt }
        [SerializeField] Camera targetCamera;
        [SerializeField] CameraMode mode = CameraMode.Overview;
        Transform follow;
        Vector3 showcasePosition;
        Vector3 showcaseLookAt;
        bool hasShowcasePose;
        BiomeWorldLabels biomeLabels;
        float nextSearch;
        public CameraMode Mode => mode;

        void Awake() { if (targetCamera == null) targetCamera = GetComponent<Camera>(); }
        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F1)) SetMode(CameraMode.Overview);
            if (Input.GetKeyDown(KeyCode.F2)) SetMode(CameraMode.FreeFlight);
            if (Input.GetKeyDown(KeyCode.F3)) SetMode(CameraMode.AnimalFollow);
            if (Input.GetKeyDown(KeyCode.F4)) SetMode(CameraMode.HerdFollow);
            if (Input.GetKeyDown(KeyCode.F5)) SetMode(CameraMode.CinematicHunt);
        }

        void LateUpdate()
        {
            if (targetCamera == null || mode == CameraMode.FreeFlight) return;
            if (hasShowcasePose)
            {
                BlendTo(showcasePosition, showcaseLookAt, 2.4f);
                return;
            }
            if (mode == CameraMode.Overview)
            {
                var p = DemoBiomeLayout.EcologyCameraPosition;
                BlendTo(p, Vector3.zero, 2f);
                return;
            }
            if (follow == null || Time.unscaledTime >= nextSearch) FindTarget();
            if (follow == null) return;
            if (mode == CameraMode.CinematicHunt)
            {
                var intent = follow.GetComponent<EcologicalIntentController>();
                if (intent != null && intent.HasGoal)
                {
                    var pursuit = intent.GoalPosition - follow.position;
                    pursuit.y = 0f;
                    if (pursuit.sqrMagnitude > 0.25f)
                    {
                        var distanceToGoal = pursuit.magnitude;
                        var direction = pursuit / distanceToGoal;
                        var midpoint = follow.position + direction * Mathf.Min(distanceToGoal * 0.5f, 7f);
                        var side = Vector3.Cross(Vector3.up, direction);
                        var identity = follow.GetComponent<CreatureIdentity>();
                        if (identity != null && (identity.Id.Value & 1) != 0) side = -side;
                        var desiredHunt = midpoint + side * (8f + Mathf.Min(4f, distanceToGoal * 0.2f))
                            + Vector3.up * (4.8f + Mathf.Min(2.5f, distanceToGoal * 0.12f));
                        BlendTo(desiredHunt, midpoint + Vector3.up * 0.8f, 3.2f);
                        return;
                    }
                }
            }
            var height = mode == CameraMode.HerdFollow ? 12f : 4.5f;
            var distance = mode == CameraMode.HerdFollow ? 13f : 7f;
            var desired = follow.position - follow.forward * distance + Vector3.up * height;
            targetCamera.transform.position = Vector3.Lerp(targetCamera.transform.position, desired, Time.deltaTime * 3f);
            var look = follow.position + Vector3.up * 0.9f;
            targetCamera.transform.rotation = Quaternion.Slerp(targetCamera.transform.rotation,
                Quaternion.LookRotation(look - targetCamera.transform.position, Vector3.up), Time.deltaTime * 4f);
        }

        void SetMode(CameraMode next)
        {
            mode = next; follow = null; nextSearch = 0f; hasShowcasePose = false;
            var behaviours = GetComponents<MonoBehaviour>();
            for (var i = 0; i < behaviours.Length; i++)
            {
                var behaviour = behaviours[i];
                if (behaviour != null && behaviour.GetType().Name == "DesktopCameraController")
                    behaviour.enabled = mode == CameraMode.FreeFlight;
            }
        }

        void BlendTo(Vector3 position, Vector3 lookAt, float speed)
        {
            var t = 1f - Mathf.Exp(-Mathf.Max(0.1f, speed) * Time.unscaledDeltaTime);
            targetCamera.transform.position = Vector3.Lerp(targetCamera.transform.position, position, t);
            var direction = lookAt - targetCamera.transform.position;
            if (direction.sqrMagnitude > 0.001f)
                targetCamera.transform.rotation = Quaternion.Slerp(targetCamera.transform.rotation,
                    Quaternion.LookRotation(direction, Vector3.up), t);
        }

        public void ShowOverview()
        {
            SetMode(CameraMode.Overview);
            SetBiomeLabelsVisible(true);
        }

        public void ShowBiome(BiomeKind biome)
        {
            SetMode(CameraMode.Overview);
            hasShowcasePose = true;
            switch (biome)
            {
                case BiomeKind.Forest:
                    showcaseLookAt = DemoBiomeLayout.ForestCenter;
                    showcasePosition = showcaseLookAt + new Vector3(14f, 28f, -26f);
                    break;
                case BiomeKind.Wetland:
                    showcaseLookAt = DemoBiomeLayout.WetlandCenter;
                    showcasePosition = showcaseLookAt + new Vector3(12f, 22f, -18f);
                    break;
                case BiomeKind.Rocky:
                    showcaseLookAt = DemoBiomeLayout.RockyCenter;
                    showcasePosition = showcaseLookAt + new Vector3(-10f, 24f, -20f);
                    break;
                default:
                    showcaseLookAt = Vector3.zero;
                    showcasePosition = DemoBiomeLayout.EcologyCameraPosition;
                    break;
            }
            SetBiomeLabelsVisible(true);
        }

        public bool FollowAnimal(Transform target)
        {
            if (target == null) return false;
            SetMode(CameraMode.AnimalFollow);
            follow = target;
            SetBiomeLabelsVisible(false);
            return true;
        }

        public bool ShowHerd()
        {
            SetMode(CameraMode.HerdFollow);
            FindTarget();
            SetBiomeLabelsVisible(false);
            return follow != null;
        }

        public bool ShowHunt()
        {
            SetMode(CameraMode.CinematicHunt);
            FindTarget();
            SetBiomeLabelsVisible(false);
            return follow != null;
        }

        public void ShowBirth(Transform offspring) => FollowAnimal(offspring);

        public void ShowEvent(EnvironmentalEventKind kind)
        {
            ShowBiome(kind == EnvironmentalEventKind.Drought ? BiomeKind.Wetland : BiomeKind.Forest);
            SetBiomeLabelsVisible(false);
        }

        public void SetBiomeLabelsVisible(bool visible)
        {
            biomeLabels = biomeLabels != null ? biomeLabels : FindObjectOfType<BiomeWorldLabels>();
            biomeLabels?.SetVisible(visible);
        }

        public void ReleaseToSandbox()
        {
            SetBiomeLabelsVisible(false);
            SetMode(CameraMode.FreeFlight);
        }

        void FindTarget()
        {
            nextSearch = Time.unscaledTime + 1f;
            var creatures = Object.FindObjectsByType<CreatureIdentity>();
            follow = null;
            for (var i = 0; i < creatures.Length; i++)
            {
                var candidate = creatures[i];
                if (candidate == null || !candidate.gameObject.activeInHierarchy) continue;
                if (mode == CameraMode.CinematicHunt)
                {
                    var intent = candidate.GetComponent<EcologicalIntentController>();
                    if (candidate.Role != CreatureRole.Predator || intent == null
                        || (intent.Intent != AnimalIntentKind.Stalk && intent.Intent != AnimalIntentKind.Chase && intent.Intent != AnimalIntentKind.Attack)) continue;
                }
                else if (mode == CameraMode.HerdFollow)
                {
                    var group = candidate.GetComponent<SocialGroupMember>();
                    if (candidate.Role != CreatureRole.Herbivore || group == null || !group.IsGroupLeader) continue;
                }
                follow = candidate.transform; break;
            }
        }
    }
}
