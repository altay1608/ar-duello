#define DUELLO_FEED_TEST
// AR oturumunu, kamerayı ve odanın zeminini (düzlemler) kodla kurar. Sahnede hazır nesne gerekmez.
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace Duello
{
    public class ArRig : MonoBehaviour
    {
        public const int ViewLayer = 30;              // eldeki silah: AR kamerası görmez, ayrı kamera çizer
        public Camera Cam { get; private set; }
        public Camera ViewCam { get; private set; }
        public ARCameraManager CamMgr { get; private set; }
        public ARCameraBackground Background { get; private set; }
        public ArFeed Feed { get; private set; }
        public ARPlaneManager Planes { get; private set; }
        public ARRaycastManager Raycasts { get; private set; }
        public AROcclusionManager Occlusion { get; private set; }
        public XROrigin Origin { get; private set; }
        public float FloorY { get; private set; }
        public bool HasFloor { get; private set; }
        /// <summary>Gelen kamera karesi sayısı (0 kalırsa kamera açılmamıştır).</summary>
        public int Frames { get; private set; }
        public void SetOcclusion(bool on) { if (Occlusion) Occlusion.enabled = on; }

        Transform m_Floor;
        static readonly List<ARRaycastHit> s_Hits = new();

        public void Build()
        {
            // her şey kapalı bir kökte kurulur, sonunda açılır: AR bileşenleri açıldığında XR Origin hazır olur
            var root = new GameObject("AR Rig");
            root.SetActive(false);
            root.transform.SetParent(transform, false);
            var session = new GameObject("AR Session");
            session.transform.SetParent(root.transform, false);
            session.AddComponent<ARSession>();
            session.AddComponent<ARInputManager>();

            var originGo = new GameObject("XR Origin");
            originGo.transform.SetParent(root.transform, false);
            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(originGo.transform, false);

            var camGo = new GameObject("AR Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(offset.transform, false);
            Cam = camGo.AddComponent<Camera>();
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = Color.black;
            Cam.nearClipPlane = 0.05f;
            Cam.farClipPlane = 60f;
            Cam.cullingMask = ~(1 << ViewLayer);
            Cam.depth = 0;
            camGo.AddComponent<AudioListener>();

            var tpd = camGo.AddComponent<TrackedPoseDriver>();
            tpd.positionInput = new InputActionProperty(new InputAction("pos", InputActionType.Value, "<XRHMD>/centerEyePosition", expectedControlType: "Vector3"));
            tpd.rotationInput = new InputActionProperty(new InputAction("rot", InputActionType.Value, "<XRHMD>/centerEyeRotation", expectedControlType: "Quaternion"));
            tpd.trackingStateInput = new InputActionProperty(new InputAction("state", InputActionType.Value, "<XRHMD>/trackingState", expectedControlType: "Integer"));

            CamMgr = camGo.AddComponent<ARCameraManager>();
            CamMgr.requestedFacingDirection = CameraFacingDirection.World;
            CamMgr.autoFocusRequested = true;
            CamMgr.requestedLightEstimation = LightEstimation.AmbientIntensity;
#if (UNITY_IOS && !UNITY_EDITOR) || DUELLO_FEED_TEST
            // iPhone: kamera görüntüsünü kendi çizicimiz basar (yerleşik arka plan bu projede çizilmiyordu)
            Feed = ArFeed.Attach(Cam, CamMgr);
            if (Feed == null) Background = camGo.AddComponent<ARCameraBackground>();
#else
            Background = camGo.AddComponent<ARCameraBackground>();
#endif
            CamMgr.frameReceived += _ => Frames++;
            Cam.allowHDR = false; Cam.allowMSAA = false;
#if !UNITY_EDITOR
            Occlusion = camGo.AddComponent<AROcclusionManager>();
            Occlusion.requestedEnvironmentDepthMode = EnvironmentDepthMode.Fastest;   // destekleyen telefonda drone duvarın arkasına girer
            Occlusion.enabled = Settings.Occlusion;   // varsayılan kapalı (LiDAR'sız telefonda işe yaramaz)
#endif

            Origin = originGo.AddComponent<XROrigin>();
            Origin.Camera = Cam;
            Origin.CameraFloorOffsetObject = offset;

            // eldeki silahı çizen kamera: gerçek dünyanın derinliğinden etkilenmez, ekrana en son çizilir
            var vGo = new GameObject("View Camera");
            vGo.transform.SetParent(camGo.transform, false);
            ViewCam = vGo.AddComponent<Camera>();
            ViewCam.clearFlags = CameraClearFlags.Depth;
            ViewCam.cullingMask = 1 << ViewLayer;
            ViewCam.nearClipPlane = 0.01f;
            ViewCam.farClipPlane = 5f;
            ViewCam.fieldOfView = 58f;
            ViewCam.depth = 1;

            // düzlem kalıbı: görünmez ama çarpışır (bomba gerçek zeminde seker)
            var holder = new GameObject("Plane Template Holder");
            holder.transform.SetParent(transform, false);
            holder.SetActive(false);
            var plane = new GameObject("AR Plane");
            plane.transform.SetParent(holder.transform, false);
            plane.AddComponent<ARPlane>();
            plane.AddComponent<MeshFilter>();
            plane.AddComponent<MeshCollider>();
            plane.AddComponent<ARPlaneMeshVisualizer>();

            Planes = originGo.AddComponent<ARPlaneManager>();
            Planes.planePrefab = plane;
            Planes.requestedDetectionMode = PlaneDetectionMode.Horizontal | PlaneDetectionMode.Vertical;
            Raycasts = originGo.AddComponent<ARRaycastManager>();

            // düzlem bulunana kadar ve düzlemlerin kenarlarında yedek zemin
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Fallback Floor";
            Destroy(floor.GetComponent<MeshRenderer>());
            floor.transform.SetParent(transform, false);
            floor.transform.localScale = new Vector3(40f, 0.2f, 40f);
            floor.GetComponent<BoxCollider>().material = new PhysicsMaterial("floor") { bounciness = 0.42f, dynamicFriction = 0.5f, staticFriction = 0.6f, bounceCombine = PhysicsMaterialCombine.Maximum };
            m_Floor = floor.transform;
            FloorY = -1.4f;
            m_Floor.position = new Vector3(0, FloorY - 0.1f, 0);

            root.SetActive(true);
        }

        float m_NextFloor;
        void Update()
        {
            if (Cam == null || Time.time < m_NextFloor) return;
            m_NextFloor = Time.time + 0.5f;
            // zemin: kameranın altındaki en büyük yatay düzlem; yoksa göz hizasının 1.4 m altı
            float best = float.NaN, bestArea = 0f;
            foreach (var p in Planes.trackables)
            {
                if (p.alignment != PlaneAlignment.HorizontalUp) continue;
                if (p.transform.position.y > Cam.transform.position.y - 0.6f) continue;   // masa değil zemin
                var a = p.size.x * p.size.y;
                if (a > bestArea) { bestArea = a; best = p.transform.position.y; }
            }
            HasFloor = !float.IsNaN(best);
            var target = HasFloor ? best : Cam.transform.position.y - 1.4f;
            FloorY = Mathf.Abs(target - FloorY) > 0.02f ? target : FloorY;
            var c = Cam.transform.position;
            m_Floor.position = new Vector3(c.x, FloorY - 0.1f, c.z);
        }

        /// <summary>Ekrandaki noktanın gösterdiği gerçek zemin noktası (düzlem yoksa tahmini zemin).</summary>
        public bool FloorPoint(Vector2 screen, out Vector3 point)
        {
            if (Raycasts.Raycast(screen, s_Hits, TrackableType.PlaneWithinPolygon))
            {
                foreach (var h in s_Hits)
                {
                    if (Planes.GetPlane(h.trackableId) is { alignment: PlaneAlignment.HorizontalUp }) { point = h.pose.position; return true; }
                }
            }
            var ray = Cam.ScreenPointToRay(screen);
            var floor = new Plane(Vector3.up, new Vector3(0, FloorY, 0));
            if (floor.Raycast(ray, out var d) && d < 12f) { point = ray.GetPoint(d); return true; }
            point = default;
            return false;
        }

        /// <summary>Oyuncunun baktığı yönde, yere paralel ileri vektör.</summary>
        public Vector3 Flat(Vector3 v) { v.y = 0; return v.sqrMagnitude < 1e-4f ? Vector3.forward : v.normalized; }
    }
}
