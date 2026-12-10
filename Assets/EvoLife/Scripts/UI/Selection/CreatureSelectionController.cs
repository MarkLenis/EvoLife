using UnityEngine;
using UnityEngine.EventSystems;
using EvoLife.Common;

namespace EvoLife.UI
{
    /// <summary>
    /// Desktop click/raycast selection. Uses existing colliders when present.
    /// </summary>
    public sealed class CreatureSelectionController : MonoBehaviour
    {
        [SerializeField] Camera raycastCamera;
        [SerializeField] LayerMask selectableLayers = ~0;
        [SerializeField] float maxDistance = 500f;
        [SerializeField] KeyCode deselectKey = KeyCode.Escape;

        readonly CreatureSelectionState state = new CreatureSelectionState();
        readonly System.Collections.Generic.List<IAnalyticsCreatureView> liveBuffer =
            new System.Collections.Generic.List<IAnalyticsCreatureView>(64);

        ILiveCreatureCatalog catalog;
        string experimentModelId;
        SelectedCreatureSnapshot secondarySnapshot = new SelectedCreatureSnapshot();

        public CreatureSelectionState State => state;

        public Transform SelectedTransform { get; private set; }
        public Transform SecondaryTransform { get; private set; }
        public SelectedCreatureSnapshot SecondarySnapshot => secondarySnapshot;

        public event System.Action SecondaryChanged;

        public void BindCatalog(ILiveCreatureCatalog liveCatalog) => catalog = liveCatalog;

        public void SetExperimentModelId(string modelId) => experimentModelId = modelId;

        public bool SelectTransform(Transform target)
        {
            if (target == null)
            {
                SelectedTransform = null;
                state.Clear();
                return false;
            }
            var identity = target.GetComponent<ICreatureIdentity>();
            if (identity == null) return false;
            SelectedTransform = target;
            state.Select(target.gameObject, BuildSnapshot(target.gameObject, identity));
            return true;
        }

        void Awake()
        {
            if (raycastCamera == null)
            {
                raycastCamera = Camera.main;
            }
        }

        void Update()
        {
            if (state.Host == null && state.Snapshot.HasSelection)
            {
                SelectedTransform = null;
                state.Clear();
            }

            if (Input.GetKeyDown(deselectKey))
            {
                SelectedTransform = null;
                ClearSecondary();
                state.Clear();
                return;
            }

            if (!Input.GetMouseButtonDown(0) || IsPointerOverUi())
            {
                return;
            }

            TrySelectUnderCursor();
        }

        public void TrySelectUnderCursor()
        {
            var cam = raycastCamera != null ? raycastCamera : Camera.main;
            if (cam == null)
            {
                return;
            }

            var ray = cam.ScreenPointToRay(Input.mousePosition);
            if (!Physics.Raycast(ray, out var hit, maxDistance, selectableLayers))
            {
                SelectedTransform = null;
                ClearSecondary();
                state.Clear();
                return;
            }

            var identity = hit.collider.GetComponentInParent<ICreatureIdentity>();
            if (identity == null)
            {
                SelectedTransform = null;
                ClearSecondary();
                state.Clear();
                return;
            }

            var root = ResolveHost(hit.collider, identity);
            if (root == null)
            {
                SelectedTransform = null;
                ClearSecondary();
                state.Clear();
                return;
            }

            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
            {
                SecondaryTransform = root.transform;
                secondarySnapshot = BuildSnapshot(root, identity);
                SecondaryChanged?.Invoke();
                return;
            }

            SelectedTransform = root.transform;
            state.Select(root, BuildSnapshot(root, identity));
        }

        public void ClearSecondary()
        {
            if (!secondarySnapshot.HasSelection && SecondaryTransform == null)
            {
                return;
            }

            SecondaryTransform = null;
            secondarySnapshot = new SelectedCreatureSnapshot();
            SecondaryChanged?.Invoke();
        }

        static GameObject ResolveHost(Collider collider, ICreatureIdentity identity)
        {
            if (collider == null)
            {
                return null;
            }

            var behaviours = collider.GetComponentsInParent<MonoBehaviour>(true);
            if (behaviours != null)
            {
                for (var i = 0; i < behaviours.Length; i++)
                {
                    if (ReferenceEquals(behaviours[i], identity))
                    {
                        return behaviours[i].gameObject;
                    }
                }
            }

            return collider.transform.root != null ? collider.transform.root.gameObject : collider.gameObject;
        }

        public SelectedCreatureSnapshot BuildSnapshot(GameObject root, ICreatureIdentity identity)
        {
            int? offspring = null;
            if (identity != null && catalog != null)
            {
                liveBuffer.Clear();
                catalog.CopyLiveViews(liveBuffer);
                offspring = CreatureInspectorPresenter.CountLivingOffspring(identity.Id, liveBuffer);
            }

            return new SelectedCreatureSnapshot
            {
                HasSelection = root != null,
                HostDestroyed = root == null,
                Identity = identity ?? (root != null ? root.GetComponent<ICreatureIdentity>() : null),
                Vitals = root != null ? root.GetComponent<IReadOnlyVitalState>() : null,
                Lineage = root != null ? root.GetComponent<ICreatureLineage>() : null,
                Policy = root != null ? root.GetComponent<IPolicyKindOwner>() : null,
                Genome = root != null ? root.GetComponent<IReadOnlyGenomeTraits>() : null,
                Episode = root != null ? root.GetComponent<IEpisodeMetrics>() : null,
                Activity = root != null ? root.GetComponent<IReadOnlyCreatureActivity>() : null,
                AiDebug = root != null ? root.GetComponent<IReadOnlyCreatureAiDebug>() : null,
                Arbitration = root != null ? root.GetComponent<IActionArbitrationTelemetry>() : null,
                Intent = root != null ? root.GetComponent<IReadOnlyAnimalIntent>() : null,
                Sleep = root != null ? root.GetComponent<IReadOnlySleepState>() : null,
                SocialGroup = root != null ? root.GetComponent<ISocialGroupView>() : null,
                Threat = root != null ? root.GetComponent<IReadOnlyThreatResponse>() : null,
                LivingOffspringCount = offspring,
                ExperimentModelId = experimentModelId,
                WorldPosition = root != null ? root.transform.position : (Vector3?)null
            };
        }

        public SelectedCreatureSnapshot RefreshSnapshot()
        {
            if (SelectedTransform == null)
            {
                return state.Snapshot;
            }

            var root = SelectedTransform.gameObject;
            var snapshot = BuildSnapshot(root, root.GetComponent<ICreatureIdentity>());
            state.UpdateSnapshot(snapshot);
            return snapshot;
        }

        static bool IsPointerOverUi()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }
    }
}
