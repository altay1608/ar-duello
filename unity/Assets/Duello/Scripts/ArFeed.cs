// iPhone'da kamera görüntüsünü kendimiz çizeriz: AR Foundation'ın yerleşik arka planı (komut tamponu) bu projede
// iPhone'da hiç çizilmiyordu (ekran temizlenmiyor, siyah/izli görüntü). Burada görüntü AR kamerasının çocuğu olan,
// her zaman ekranı kaplayan bir dörtgene basılır; kamera projeksiyonu da ARKit'ten alınır.
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace Duello
{
    public class ArFeed : MonoBehaviour
    {
        ARCameraManager m_Mgr; Camera m_Cam; Material m_Mat; MeshRenderer m_R;
        static readonly int k_Display = Shader.PropertyToID("_UnityDisplayTransform");
        public int Frames { get; private set; }

        public static ArFeed Attach(Camera cam, ARCameraManager mgr)
        {
            var sh = Resources.Load<Shader>("Shaders/ArKitFeed");
            if (sh == null || !sh.isSupported) { Debug.LogWarning("[Duello] ArKitFeed shader yok"); return null; }
            var go = new GameObject("Camera Feed");
            go.transform.SetParent(cam.transform, false);
            go.layer = cam.gameObject.layer;
            var f = go.AddComponent<ArFeed>();
            f.m_Cam = cam; f.m_Mgr = mgr;
            f.m_Mat = new Material(sh) { name = "ArKitFeed" };
            var mesh = new Mesh { name = "FeedQuad" };
            mesh.vertices = new[] { new Vector3(-1, -1, 0), new Vector3(-1, 1, 0), new Vector3(1, 1, 0), new Vector3(1, -1, 0) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);   // asla görüş dışı sayılmasın
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            f.m_R = go.AddComponent<MeshRenderer>(); f.m_R.sharedMaterial = f.m_Mat;
            f.m_R.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; f.m_R.receiveShadows = false;
            f.m_R.enabled = false;   // ilk kare gelince açılır
            mgr.frameReceived += f.OnFrame;
            return f;
        }

        void OnFrame(ARCameraFrameEventArgs e)
        {
            for (int i = 0; i < e.textures.Count; i++) m_Mat.SetTexture(e.propertyNameIds[i], e.textures[i]);
            if (e.displayMatrix.HasValue) m_Mat.SetMatrix(k_Display, e.displayMatrix.Value);
            if (e.projectionMatrix.HasValue) m_Cam.projectionMatrix = e.projectionMatrix.Value;
            if (e.textures.Count > 0) { m_R.enabled = true; Frames++; }
        }

        void OnDestroy() { if (m_Mgr) m_Mgr.frameReceived -= OnFrame; }
    }
}
