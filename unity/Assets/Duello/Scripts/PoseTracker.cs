// Kameradaki insanın 33 vücut noktasını bulur (Google BlazePose, Unity Inference Engine ile telefonda çalışır).
// Görüntü, ekranda görünen haliyle (AR arka plan malzemesi) küçük bir dokuya kopyalanır; böylece noktalar
// doğrudan ekran koordinatına denk gelir.
using System;
using Unity.InferenceEngine;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace Duello
{
    public class PoseTracker : MonoBehaviour
    {
        public const int K = 33;
        /// <summary>Ekran pikseli (Unity: sol alt köşe 0,0).</summary>
        public readonly Vector2[] Screen = new Vector2[K];
        public readonly float[] Vis = new float[K];
        public bool HasPose { get; private set; }
        public float LastSeen { get; private set; } = -10f;
        public bool Running = true;
        public bool FlipY;                                 // bazı cihazlarda kopya ters çıkarsa

        ARCameraBackground m_Bg;
        RenderTexture m_Rt;
        Worker m_Det, m_Lm;
        Tensor<float> m_DetIn, m_LmIn;
        float[,] m_Anchors;
        Awaitable m_Loop;
        const int DetSize = 224, LmSize = 256, Anchors = 2254;
        const float ScoreMin = 0.6f;
        readonly Vector2[] m_Raw = new Vector2[K];

        public void Init(ARCameraBackground bg)
        {
            m_Bg = bg;
            m_Anchors = BlazeUtils.LoadAnchors(Resources.Load<TextAsset>("Data/anchors").text, Anchors);
            var detModel = ModelLoader.Load(Resources.Load<ModelAsset>("Models/pose_detection"));
            var g = new FunctionalGraph();
            var input = g.AddInput(detModel, 0);
            var outs = Functional.Forward(detModel, input);
            var sel = BlazeUtils.ArgMaxFiltering(outs[0], outs[1]);
            detModel = g.Compile(sel.Item1, sel.Item2, sel.Item3);
            var backend = SystemInfo.supportsComputeShaders ? BackendType.GPUCompute : BackendType.CPU;
            m_Det = new Worker(detModel, backend);
            m_Lm = new Worker(ModelLoader.Load(Resources.Load<ModelAsset>("Models/pose_landmarks_detector_lite")), backend);
            m_DetIn = new Tensor<float>(new TensorShape(1, DetSize, DetSize, 3));
            m_LmIn = new Tensor<float>(new TensorShape(1, LmSize, LmSize, 3));
            m_Loop = Loop();
        }

        void EnsureRt()
        {
            int w = 320, h = Mathf.Max(64, Mathf.RoundToInt(320f * UnityEngine.Screen.height / Mathf.Max(1, UnityEngine.Screen.width)));
            if (m_Rt != null && m_Rt.width == w && m_Rt.height == h) return;
            if (m_Rt != null) m_Rt.Release();
            m_Rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32) { name = "PoseInput" };
            m_Rt.Create();
        }

        async Awaitable Loop()
        {
            while (true)
            {
                try
                {
                    if (!Running || m_Bg == null || m_Bg.material == null) { await Awaitable.NextFrameAsync(); continue; }
                    await Awaitable.EndOfFrameAsync();
                    EnsureRt();
                    Graphics.Blit(null, m_Rt, m_Bg.material);
                    await Detect(m_Rt);
                }
                catch (OperationCanceledException) { break; }
                catch (Exception e) { Debug.LogWarning("[Duello] poz: " + e.Message); await Awaitable.WaitForSecondsAsync(0.3f); }
            }
        }

        async Awaitable Detect(Texture tex)
        {
            float tw = tex.width, th = tex.height, size = Mathf.Max(tw, th);
            var scale = size / DetSize;
            var M = BlazeUtils.mul(BlazeUtils.TranslationMatrix(0.5f * (new float2(tw, th) + new float2(-size, size))), BlazeUtils.ScaleMatrix(new float2(scale, -scale)));
            BlazeUtils.SampleImageAffine(tex, m_DetIn, M);
            m_Det.Schedule(m_DetIn);
            using var idxT = await (m_Det.PeekOutput(0) as Tensor<int>).ReadbackAndCloneAsync();
            using var scoreT = await (m_Det.PeekOutput(1) as Tensor<float>).ReadbackAndCloneAsync();
            using var boxT = await (m_Det.PeekOutput(2) as Tensor<float>).ReadbackAndCloneAsync();
            if (scoreT[0] < ScoreMin) { if (Time.time - LastSeen > 0.35f) HasPose = false; return; }

            var idx = idxT[0];
            var anchor = DetSize * new float2(m_Anchors[idx, 0], m_Anchors[idx, 1]);
            var kp1 = BlazeUtils.mul(M, anchor + new float2(boxT[0, 0, 4], boxT[0, 0, 5]));
            var kp2 = BlazeUtils.mul(M, anchor + new float2(boxT[0, 0, 6], boxT[0, 0, 7]));
            var d = kp2 - kp1;
            var radius = 1.25f * math.length(d);
            var theta = math.atan2(d.y, d.x);
            var o2 = new float2(0.5f * LmSize, 0.5f * LmSize);
            var s2 = radius / (0.5f * LmSize);
            var M2 = BlazeUtils.mul(BlazeUtils.mul(BlazeUtils.mul(BlazeUtils.TranslationMatrix(kp1), BlazeUtils.ScaleMatrix(new float2(s2, -s2))), BlazeUtils.RotationMatrix(0.5f * Mathf.PI - theta)), BlazeUtils.TranslationMatrix(-o2));
            BlazeUtils.SampleImageAffine(tex, m_LmIn, M2);
            m_Lm.Schedule(m_LmIn);
            using var lm = await (m_Lm.PeekOutput("Identity") as Tensor<float>).ReadbackAndCloneAsync();

            float sx = UnityEngine.Screen.width / tw, sy = UnityEngine.Screen.height / th;
            for (var i = 0; i < K; i++)
            {
                var p = BlazeUtils.mul(M2, new float2(lm[5 * i], lm[5 * i + 1]));
                var y = FlipY ? th - p.y : p.y;
                var v = Mathf.Min(Sigmoid(lm[5 * i + 3]), Sigmoid(lm[5 * i + 4]));
                var target = new Vector2(p.x * sx, y * sy);
                // hafif yumuşatma: titremeyi azaltır, hızlı hareketi geciktirmez
                Screen[i] = HasPose && Vis[i] > 0.3f ? Vector2.Lerp(Screen[i], target, 0.65f) : target;
                Vis[i] = v;
            }
            HasPose = true;
            LastSeen = Time.time;
        }

        static float Sigmoid(float x) => x >= 0 && x <= 1 ? x : 1f / (1f + Mathf.Exp(-x));

        void OnDestroy()
        {
            m_Loop?.Cancel();
            m_Det?.Dispose(); m_Lm?.Dispose(); m_DetIn?.Dispose(); m_LmIn?.Dispose();
            if (m_Rt != null) m_Rt.Release();
        }
    }
}
