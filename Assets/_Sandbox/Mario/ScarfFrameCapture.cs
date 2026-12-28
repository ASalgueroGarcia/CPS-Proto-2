using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>
/// Sandbox utility: captures offscreen 3/4 side-by-side PNG frames of Sarah_Hybrid (Cloth)
/// and Sarah_ScarfBoneResolver during one full CostumeTestMover cycle into Logs/ScarfCaptures/,
/// alongside a per-frame kinematics metrics.txt for objective analysis.
/// </summary>
[DefaultExecutionOrder(200)] // After Animator, ModelTurnSmoother, and ScarfBoneResolver (50)
public class ScarfFrameCapture : MonoBehaviour
{
    [Header("Targets")]
    [SerializeField] private Transform leftSarah;  // Sarah_Hybrid (Cloth)
    [SerializeField] private Transform rightSarah; // Sarah_ScarfBoneResolver
    [SerializeField] private CostumeTestMover mover;

    [Header("Capture Settings")]
    [SerializeField] private bool captureOnPlay = true;
    [SerializeField] private int width = 1280;
    [SerializeField] private int height = 720;
    [SerializeField] private Vector3 cameraOffset = new Vector3(3.4f, 2.0f, -3.8f);
    [SerializeField] private float lookHeight = 0.95f;
    [SerializeField] private float sampleInterval = 0.35f;
    [SerializeField] private float postTransitionDelay = 0.08f;

    private Camera offscreenCam;
    private RenderTexture rt;
    private Texture2D readback;
    private string outputDir;
    private readonly StringBuilder metrics = new StringBuilder();

    private Transform[] rightScarfBones;
    private Vector3 lastTipPos;
    private Vector3 lastRootPos;
    private bool hasLastPos;

    private string lastStep;
    private float nextSampleTime;
    private float pendingTransitionCaptureTime = -1f;
    private float elapsed;
    private int frameIndex;
    private bool finished;
    private int teleportCount;

    private void Awake()
    {
        if (!captureOnPlay || leftSarah == null || rightSarah == null)
        {
            enabled = false;
            return;
        }

        if (mover == null) mover = rightSarah.GetComponent<CostumeTestMover>();

        outputDir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "ScarfCaptures"));
        if (Directory.Exists(outputDir))
        {
            foreach (string file in Directory.GetFiles(outputDir))
                File.Delete(file);
        }
        else
        {
            Directory.CreateDirectory(outputDir);
        }

        // Collect right Sarah's scarf bone chain for numerical metrics
        Transform scarfStart = FindChildRecursive(rightSarah, "Scarf_Start");
        if (scarfStart != null)
        {
            var list = new List<Transform>();
            Transform cur = scarfStart;
            while (cur != null)
            {
                list.Add(cur);
                cur = cur.childCount > 0 ? cur.GetChild(0) : null;
            }
            rightScarfBones = list.ToArray();
        }

        var camObj = new GameObject("ScarfOffscreenCaptureCamera") { hideFlags = HideFlags.HideAndDontSave };
        offscreenCam = camObj.AddComponent<Camera>();
        offscreenCam.enabled = false;
        offscreenCam.fieldOfView = 38f;
        offscreenCam.clearFlags = CameraClearFlags.Skybox;
        offscreenCam.nearClipPlane = 0.1f;
        offscreenCam.farClipPlane = 100f;

        rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        readback = new Texture2D(width, height, TextureFormat.RGB24, false);

        metrics.AppendLine("file,time,step,rootSpeed_ms,tipSpeed_ms,maxJointAngle_deg,avgJointAngle_deg,tipHeight_m,chainLength_m");
    }

    private void OnEnable()
    {
        if (mover != null) mover.Teleported += OnTeleported;
    }

    private void OnDisable()
    {
        if (mover != null) mover.Teleported -= OnTeleported;
    }

    private void OnDestroy()
    {
        FlushMetrics();
        if (offscreenCam != null) Destroy(offscreenCam.gameObject);
        if (rt != null) { rt.Release(); Destroy(rt); }
        if (readback != null) Destroy(readback);
    }

    private void OnTeleported()
    {
        teleportCount++;
        // Capture right after the first teleport, then finish the cycle
        pendingTransitionCaptureTime = elapsed + 0.04f;
    }

    private void LateUpdate()
    {
        if (finished || offscreenCam == null) return;

        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        elapsed += dt;

        string step = mover != null && !string.IsNullOrEmpty(mover.CurrentStep) ? mover.CurrentStep : "Init";
        bool stepChanged = step != lastStep;
        if (stepChanged)
        {
            lastStep = step;
            pendingTransitionCaptureTime = elapsed + postTransitionDelay;
        }

        bool shouldCapture = false;
        string tag = step;
        if (pendingTransitionCaptureTime >= 0f && elapsed >= pendingTransitionCaptureTime)
        {
            shouldCapture = true;
            tag = teleportCount > 0 ? "PostTeleport" : step + "_peak";
            pendingTransitionCaptureTime = -1f;
        }
        else if (elapsed >= nextSampleTime)
        {
            shouldCapture = true;
            nextSampleTime = elapsed + sampleInterval;
        }

        if (shouldCapture)
        {
            CaptureFrame(tag, dt);
            if (teleportCount > 0 && tag == "PostTeleport")
            {
                finished = true;
                FlushMetrics();
                Debug.Log($"[ScarfFrameCapture] Ciclo completo capturado ({frameIndex} frames) en: {outputDir}", this);
            }
        }

        UpdateKinematicsCache();
    }

    private void CaptureFrame(string tag, float dt)
    {
        Vector3 center = (leftSarah.position + rightSarah.position) * 0.5f;
        Vector3 lookTarget = center + Vector3.up * lookHeight;

        offscreenCam.transform.position = center + cameraOffset;
        offscreenCam.transform.LookAt(lookTarget, Vector3.up);

        RenderTexture prevActive = RenderTexture.active;
        offscreenCam.targetTexture = rt;
        offscreenCam.Render();
        RenderTexture.active = rt;
        readback.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        readback.Apply();
        offscreenCam.targetTexture = null;
        RenderTexture.active = prevActive;

        frameIndex++;
        string fileName = $"{frameIndex:D2}_{tag}.png";
        File.WriteAllBytes(Path.Combine(outputDir, fileName), readback.EncodeToPNG());

        RecordMetrics(fileName, tag, dt);
    }

    private void RecordMetrics(string fileName, string tag, float dt)
    {
        if (rightScarfBones == null || rightScarfBones.Length < 3) return;

        Vector3 rootPos = rightScarfBones[0].position;
        Vector3 tipPos = rightScarfBones[rightScarfBones.Length - 1].position;
        float rootSpeed = hasLastPos ? Vector3.Distance(rootPos, lastRootPos) / dt : 0f;
        float tipSpeed = hasLastPos ? Vector3.Distance(tipPos, lastTipPos) / dt : 0f;

        float maxAngle = 0f;
        float sumAngle = 0f;
        int angleCount = 0;
        float chainLen = 0f;

        for (int i = 0; i < rightScarfBones.Length - 1; i++)
            chainLen += Vector3.Distance(rightScarfBones[i].position, rightScarfBones[i + 1].position);

        for (int i = 2; i < rightScarfBones.Length - 1; i++)
        {
            Vector3 d0 = (rightScarfBones[i].position - rightScarfBones[i - 1].position).normalized;
            Vector3 d1 = (rightScarfBones[i + 1].position - rightScarfBones[i].position).normalized;
            float a = Vector3.Angle(d0, d1);
            if (a > maxAngle) maxAngle = a;
            sumAngle += a;
            angleCount++;
        }

        float avgAngle = angleCount > 0 ? sumAngle / angleCount : 0f;
        float tipHeight = tipPos.y - rightSarah.position.y;

        metrics.AppendLine($"{fileName},{elapsed:F3},{tag},{rootSpeed:F2},{tipSpeed:F2},{maxAngle:F1},{avgAngle:F1},{tipHeight:F3},{chainLen:F3}");
    }

    private void UpdateKinematicsCache()
    {
        if (rightScarfBones == null || rightScarfBones.Length < 2) return;
        lastRootPos = rightScarfBones[0].position;
        lastTipPos = rightScarfBones[rightScarfBones.Length - 1].position;
        hasLastPos = true;
    }

    private void FlushMetrics()
    {
        if (string.IsNullOrEmpty(outputDir) || metrics.Length == 0) return;
        File.WriteAllText(Path.Combine(outputDir, "metrics.txt"), metrics.ToString());
    }

    private static Transform FindChildRecursive(Transform root, string name)
    {
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildRecursive(root.GetChild(i), name);
            if (found != null) return found;
        }
        return null;
    }
}
