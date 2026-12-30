using UnityEngine;

/// <summary>
/// Runtime visual and combat-telegraph controller for Alice in Wonderland.
/// Manages Small/Big model swap, pastry transition prop, floorboard burrow visuals,
/// Scythe 180-degree arc, Tea Gun occluded laser beam, 3m Slam telegraph + shockwave,
/// and subtle Body Slam contact ring using pre-built pooled meshes (zero per-frame allocs).
/// </summary>
public sealed class AliceVisualTelegraphs : MonoBehaviour
{
    [Header("Character Roots")]
    [SerializeField] private Transform smallVisualRoot;
    [SerializeField] private Transform bigVisualRoot;
    [SerializeField] private Transform pastryProp;
    [SerializeField] private Transform muzzleAnchor;

    [Header("Colors")]
    [SerializeField] private Color bodySlamRingColor = new Color(0.9f, 0.25f, 0.35f, 0.16f);
    [SerializeField] private Color scytheWarnColor = new Color(0.95f, 0.18f, 0.22f, 0.34f);
    [SerializeField] private Color scytheFlashColor = new Color(1f, 0.85f, 0.85f, 0.72f);
    [SerializeField] private Color teaGunWarmupColor = new Color(0.25f, 0.9f, 0.75f, 0.45f);
    [SerializeField] private Color teaGunBeamColor = new Color(0.15f, 1f, 0.72f, 0.95f);
    [SerializeField] private Color slamRingColor = new Color(0.95f, 0.12f, 0.22f, 0.75f);
    [SerializeField] private Color slamFillColor = new Color(0.9f, 0.1f, 0.18f, 0.32f);
    [SerializeField] private Color burrowDustColor = new Color(0.45f, 0.28f, 0.16f, 0.78f);
    [SerializeField] private Color hitFlashColor = Color.white;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private readonly System.Collections.Generic.List<Mesh> createdMeshes = new System.Collections.Generic.List<Mesh>();
    private GameObject scytheTelegraphGo;
    private Material scytheMat;
    private GameObject slamOuterGo;
    private GameObject slamFillGo;
    private Material slamOuterMat;
    private Material slamFillMat;
    private GameObject bodySlamRingGo;
    private Material bodySlamMat;
    private GameObject shockwaveGo;
    private Material shockwaveMat;
    private GameObject burrowMarkerGo;
    private Material burrowMat;
    private LineRenderer teaGunLine;
    private GameObject teaGunImpactGo;
    private Material teaGunMat;

    private Renderer[] smallRenderers;
    private Renderer[] bigRenderers;
    private MaterialPropertyBlock hitFlashBlock;
    private float hitFlashUntil;

    private float shockwaveTimer = -1f;
    private float shockwaveMaxRadius = 3f;
    private Vector3 pastryBaseLocalPos = new Vector3(0.45f, 1.15f, 0.45f);
    private bool initialized;
    private GameObject aura;
    private Material auraMaterial;
    private Transform posedRoot;
    private Quaternion rootRest;
    private Transform leftArm, rightArm;
    private Quaternion leftRest, rightRest;

    // The exported rigs have no clips. Pose relative to bind rotations so motion never accumulates.
    public void Pose(AlicePhase phase, AliceAttackSubPhase sub, float t, bool moving)
    {
        bool big = bigVisualRoot != null && bigVisualRoot.gameObject.activeSelf;
        Transform root = big ? bigVisualRoot : smallVisualRoot;
        if (root == null) return;
        if (root != posedRoot)
        {
            posedRoot = root;
            rootRest = root.localRotation;
            leftArm = rightArm = null;
            foreach (Transform bone in root.GetComponentsInChildren<Transform>(true))
            {
                if (bone.name == "Arm_Start_L") leftArm = bone;
                if (bone.name == "Arm_Start_R") rightArm = bone;
            }
            if (leftArm) leftRest = leftArm.localRotation;
            if (rightArm) rightRest = rightArm.localRotation;
        }

        bool transition = phase == AlicePhase.StageTransition;
        bool slam = phase == AlicePhase.SlammingAttack;
        bool swing = phase == AlicePhase.ScytheAttack;
        bool windup = sub == AliceAttackSubPhase.Anticipation;
        float stride = moving ? Mathf.Sin(Time.time * 14f) : 0f;
        float lift = slam ? (windup ? t : 0f) : transition ? Mathf.Sin(t * Mathf.PI) : 0f;
        float yaw = swing ? (windup ? -55f * t : sub == AliceAttackSubPhase.Active
            ? Mathf.Lerp(-55f, 65f, t) : 65f * (1f - t)) : stride * 7f;
        float pitch = slam ? (windup ? -22f * t : 32f * (1f - t)) : moving ? 12f : 0f;
        root.localRotation = Quaternion.Euler(pitch, yaw, 0f) * rootRest;
        if (phase != AlicePhase.Teleporting)
            root.localPosition = Vector3.up * (lift * 0.55f + Mathf.Abs(stride) * 0.11f);

        if (leftArm && rightArm && (ActiveAnimator == null || ActiveAnimator.runtimeAnimatorController == null))
        {
            float lower = swing || phase == AlicePhase.TeaGunAttack ? 5f : 52f - lift * 105f;
            leftArm.localRotation = leftRest;
            rightArm.localRotation = rightRest;
            leftArm.Rotate(transform.forward, lower, Space.World);
            rightArm.Rotate(transform.forward, -lower, Space.World);
            leftArm.Rotate(transform.right, stride * 28f, Space.World);
            rightArm.Rotate(transform.right, -stride * 28f, Space.World);
        }

        aura.SetActive((transition || big) && phase != AlicePhase.Teleporting && phase != AlicePhase.Dead);
        float radius = transition ? 0.6f + 2.8f * Mathf.Sin(t * Mathf.PI) : 1.24f + 0.09f * Mathf.Sin(Time.time * 6f);
        aura.transform.localScale = new Vector3(radius, 1f, radius);
    }

    public Animator SmallAnimator { get; private set; }
    public Animator BigAnimator { get; private set; }

    public Animator ActiveAnimator =>
        bigVisualRoot != null && bigVisualRoot.gameObject.activeSelf ? BigAnimator : SmallAnimator;

    public void ConfigureRoots(Transform smallRoot, Transform bigRoot, Transform pastry, Transform muzzle)
    {
        smallVisualRoot = smallRoot;
        bigVisualRoot = bigRoot;
        pastryProp = pastry;
        muzzleAnchor = muzzle;
        CacheAnimatorsAndRenderers();
    }

    private void Awake()
    {
        EnsureInitialized();
    }

    public void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;

        hitFlashBlock = new MaterialPropertyBlock();
        CacheAnimatorsAndRenderers();

        if (pastryProp != null)
        {
            pastryBaseLocalPos = pastryProp.localPosition;
            pastryProp.gameObject.SetActive(false);
        }

        if (smallVisualRoot != null) smallVisualRoot.gameObject.SetActive(true);
        if (bigVisualRoot != null) bigVisualRoot.gameObject.SetActive(false);

        scytheTelegraphGo = CreateFlatMeshObject("VFX_ScytheArc", BuildSectorMesh(180f, 28), scytheWarnColor, out scytheMat);
        slamOuterGo = CreateFlatMeshObject("VFX_SlamRing", BuildRingMesh(0.92f, 1.0f, 40), slamRingColor, out slamOuterMat);
        slamFillGo = CreateFlatMeshObject("VFX_SlamFill", BuildDiscMesh(40), slamFillColor, out slamFillMat);
        bodySlamRingGo = CreateFlatMeshObject("VFX_BodySlamRing", BuildRingMesh(0.86f, 1.0f, 32), bodySlamRingColor, out bodySlamMat);
        shockwaveGo = CreateFlatMeshObject("VFX_SlamShockwave", BuildRingMesh(0.76f, 1.0f, 40), slamRingColor, out shockwaveMat);
        burrowMarkerGo = CreateFlatMeshObject("VFX_BurrowCrack", BuildDiscMesh(20), burrowDustColor, out burrowMat);

        aura = CreateFlatMeshObject("VFX_StageAura", BuildRingMesh(0.87f, 1f, 48),
            new Color(1f, 0.46f, 0.04f, 0.8f), out auraMaterial);
        aura.transform.localPosition = Vector3.up * 0.5f;
        CreateTeaGunVisuals();
        HideAllCombatTelegraphs();
    }

    private void OnDestroy()
    {
        DestroyRuntimeObject(auraMaterial);
        DestroyRuntimeObject(scytheMat);
        DestroyRuntimeObject(slamOuterMat);
        DestroyRuntimeObject(slamFillMat);
        DestroyRuntimeObject(bodySlamMat);
        DestroyRuntimeObject(shockwaveMat);
        DestroyRuntimeObject(burrowMat);
        DestroyRuntimeObject(teaGunMat);
        for (int i = 0; i < createdMeshes.Count; i++)
            DestroyRuntimeObject(createdMeshes[i]);
        createdMeshes.Clear();
    }

    private static void DestroyRuntimeObject(Object obj)
    {
        if (obj == null) return;
        if (Application.isPlaying) Destroy(obj);
        else DestroyImmediate(obj);
    }

    public Vector3 GetMuzzleWorldPosition()
    {
        if (muzzleAnchor != null) return muzzleAnchor.position;
        bool isBig = bigVisualRoot != null && bigVisualRoot.gameObject.activeSelf;
        float height = isBig ? 1.55f : 1.1f;
        return transform.position + Vector3.up * height + transform.forward * 0.65f;
    }

    public void FlashHit(float duration = 0.12f)
    {
        EnsureInitialized();
        hitFlashUntil = Time.time + duration;
        ApplyHitFlash(1f);
    }

    private void LateUpdate()
    {
        if (!initialized) return;

        if (hitFlashUntil > 0f)
        {
            if (Time.time >= hitFlashUntil)
            {
                hitFlashUntil = 0f;
                ApplyHitFlash(0f);
            }
        }

        if (shockwaveTimer >= 0f && shockwaveGo != null)
        {
            shockwaveTimer += Time.deltaTime;
            const float duration = 0.35f;
            if (shockwaveTimer >= duration)
            {
                shockwaveTimer = -1f;
                shockwaveGo.SetActive(false);
            }
            else
            {
                float t = shockwaveTimer / duration;
                float r = Mathf.Lerp(0.4f, shockwaveMaxRadius * 1.1f, t);
                shockwaveGo.transform.localScale = new Vector3(r, 1f, r);
                SetMaterialAlpha(shockwaveMat, (1f - t) * 0.85f);
            }
        }
    }

    public void ShowBodySlamRing(bool visible, float radius)
    {
        EnsureInitialized();
        if (bodySlamRingGo == null) return;
        bodySlamRingGo.SetActive(visible);
        if (visible)
        {
            bodySlamRingGo.transform.position = new Vector3(transform.position.x, transform.position.y + 0.54f, transform.position.z);
            bodySlamRingGo.transform.localScale = new Vector3(radius, 1f, radius);
        }
    }

    public void ShowScytheTelegraph(Vector3 forwardFlat, float range, float arcDegrees, float fillProgress, bool isActiveFlash)
    {
        EnsureInitialized();
        if (scytheTelegraphGo == null) return;

        scytheTelegraphGo.SetActive(true);
        scytheTelegraphGo.transform.position = new Vector3(transform.position.x, transform.position.y + 0.56f, transform.position.z);
        if (forwardFlat.sqrMagnitude > 0.0001f)
            scytheTelegraphGo.transform.rotation = Quaternion.LookRotation(forwardFlat, Vector3.up);

        float scale = range;
        scytheTelegraphGo.transform.localScale = new Vector3(scale, 1f, scale);
        Color c = isActiveFlash ? scytheFlashColor : scytheWarnColor;
        if (!isActiveFlash) c.a = Mathf.Lerp(0.32f, 0.75f, fillProgress);
        SetMaterialColor(scytheMat, c);
    }

    public void HideScytheTelegraph()
    {
        if (scytheTelegraphGo != null) scytheTelegraphGo.SetActive(false);
    }

    public void ShowTeaGunBeam(Vector3 origin, Vector3 endPoint, bool isWarmup)
    {
        EnsureInitialized();
        if (teaGunLine == null) return;

        teaGunLine.enabled = true;
        teaGunLine.positionCount = 2;
        teaGunLine.SetPosition(0, origin);
        teaGunLine.SetPosition(1, endPoint);
        float width = isWarmup ? 0.08f : 0.24f + Mathf.Sin(Time.time * 28f) * 0.04f;
        teaGunLine.startWidth = width;
        teaGunLine.endWidth = width * 0.85f;
        Color c = isWarmup ? teaGunWarmupColor : teaGunBeamColor;
        SetMaterialColor(teaGunMat, c);
        teaGunLine.startColor = c;
        teaGunLine.endColor = c;

        if (teaGunImpactGo != null)
        {
            teaGunImpactGo.SetActive(!isWarmup);
            teaGunImpactGo.transform.position = endPoint;
            float pulse = 0.26f + Mathf.Sin(Time.time * 32f) * 0.06f;
            teaGunImpactGo.transform.localScale = Vector3.one * pulse;
        }
    }

    public void HideTeaGunBeam()
    {
        if (teaGunLine != null) teaGunLine.enabled = false;
        if (teaGunImpactGo != null) teaGunImpactGo.SetActive(false);
    }

    public void ShowSlamTelegraph(Vector3 center, float radius, float fillProgress)
    {
        EnsureInitialized();
        Vector3 ground = new Vector3(center.x, center.y + 0.55f, center.z);
        if (slamOuterGo != null)
        {
            slamOuterGo.SetActive(true);
            slamOuterGo.transform.position = ground;
            slamOuterGo.transform.localScale = new Vector3(radius, 1f, radius);
        }

        if (slamFillGo != null)
        {
            slamFillGo.SetActive(true);
            slamFillGo.transform.position = ground + Vector3.up * 0.005f;
            float r = Mathf.Max(0.15f, radius * Mathf.Clamp01(fillProgress));
            slamFillGo.transform.localScale = new Vector3(r, 1f, r);
        }
    }

    public void HideSlamTelegraph()
    {
        if (slamOuterGo != null) slamOuterGo.SetActive(false);
        if (slamFillGo != null) slamFillGo.SetActive(false);
    }

    public void TriggerSlamShockwave(Vector3 center, float radius)
    {
        EnsureInitialized();
        HideSlamTelegraph();
        if (shockwaveGo == null) return;
        shockwaveMaxRadius = radius;
        shockwaveTimer = 0f;
        shockwaveGo.SetActive(true);
        shockwaveGo.transform.position = new Vector3(center.x, center.y + 0.57f, center.z);
        shockwaveGo.transform.localScale = Vector3.one * 0.4f;
    }

    public void ApplyStageTransitionVisual(float normalizedProgress, float stage2ScaleMultiplier)
    {
        EnsureInitialized();
        float t = Mathf.Clamp01(normalizedProgress);

        if (pastryProp != null)
        {
            bool showPastry = t < 0.55f;
            pastryProp.gameObject.SetActive(showPastry);
            if (showPastry)
            {
                float eatT = Mathf.Clamp01(t / 0.5f);
                pastryProp.localPosition = Vector3.Lerp(pastryBaseLocalPos, new Vector3(0f, 2.1f, 0.35f), eatT);
                pastryProp.localScale = Vector3.one * Mathf.Lerp(0.8f, 0.08f, eatT * eatT);
            }
        }

        if (t < 0.55f)
        {
            if (smallVisualRoot != null)
            {
                smallVisualRoot.gameObject.SetActive(true);
                float grow = Mathf.Lerp(1f, 1.4f, t / 0.55f);
                smallVisualRoot.localScale = Vector3.one * grow;
                smallVisualRoot.localPosition = Vector3.zero;
            }
            if (bigVisualRoot != null) bigVisualRoot.gameObject.SetActive(false);
        }
        else
        {
            if (smallVisualRoot != null)
            {
                smallVisualRoot.localScale = Vector3.one;
                smallVisualRoot.gameObject.SetActive(false);
            }
            if (bigVisualRoot != null)
            {
                bigVisualRoot.gameObject.SetActive(true);
                float settleT = (t - 0.55f) / 0.45f;
                float bounce = Mathf.Lerp(1.25f, 1f, settleT) * Mathf.Max(1f, stage2ScaleMultiplier);
                bigVisualRoot.localScale = Vector3.one * bounce;
                bigVisualRoot.localPosition = Vector3.zero;
            }
        }
    }

    public void SetStage2ActiveImmediate(float stage2ScaleMultiplier)
    {
        EnsureInitialized();
        if (pastryProp != null) pastryProp.gameObject.SetActive(false);
        if (smallVisualRoot != null) smallVisualRoot.gameObject.SetActive(false);
        if (bigVisualRoot != null)
        {
            bigVisualRoot.gameObject.SetActive(true);
            bigVisualRoot.localScale = Vector3.one * Mathf.Max(1f, stage2ScaleMultiplier);
            bigVisualRoot.localPosition = Vector3.zero;
        }
    }

    public void ApplyBurrowVisual(AliceAttackSubPhase subPhase, float normalizedProgress)
    {
        EnsureInitialized();
        Transform activeRoot = bigVisualRoot != null && bigVisualRoot.gameObject.activeSelf ? bigVisualRoot : smallVisualRoot;

        switch (subPhase)
        {
            case AliceAttackSubPhase.BurrowDigging:
                if (activeRoot != null)
                {
                    activeRoot.gameObject.SetActive(true);
                    activeRoot.localPosition = Vector3.down * Mathf.Lerp(0f, 2.4f, normalizedProgress);
                }
                ShowBurrowMarker(1.3f);
                break;

            case AliceAttackSubPhase.BurrowMoving:
                if (activeRoot != null)
                {
                    activeRoot.gameObject.SetActive(false);
                    activeRoot.localPosition = Vector3.zero;
                }
                ShowBurrowMarker(0.95f + Mathf.Sin(Time.time * 24f) * 0.15f);
                break;

            case AliceAttackSubPhase.BurrowEmerging:
                if (activeRoot != null)
                {
                    activeRoot.gameObject.SetActive(true);
                    activeRoot.localPosition = Vector3.down * Mathf.Lerp(2.4f, 0f, normalizedProgress);
                }
                ShowBurrowMarker(1.4f * (1f - normalizedProgress * 0.5f));
                break;

            default:
                if (activeRoot != null)
                {
                    activeRoot.gameObject.SetActive(true);
                    activeRoot.localPosition = Vector3.zero;
                }
                if (burrowMarkerGo != null) burrowMarkerGo.SetActive(false);
                break;
        }
    }

    public void HideAllCombatTelegraphs()
    {
        HideScytheTelegraph();
        HideTeaGunBeam();
        HideSlamTelegraph();
        if (aura != null) aura.SetActive(false);
        if (bodySlamRingGo != null) bodySlamRingGo.SetActive(false);
        if (burrowMarkerGo != null) burrowMarkerGo.SetActive(false);
        if (shockwaveGo != null) shockwaveGo.SetActive(false);
        if (pastryProp != null) pastryProp.gameObject.SetActive(false);
        shockwaveTimer = -1f;
    }

    private void ShowBurrowMarker(float radius)
    {
        if (burrowMarkerGo == null) return;
        burrowMarkerGo.SetActive(true);
        burrowMarkerGo.transform.position = new Vector3(transform.position.x, transform.position.y + 0.55f, transform.position.z);
        burrowMarkerGo.transform.localScale = new Vector3(radius, 1f, radius);
    }

    private void CacheAnimatorsAndRenderers()
    {
        if (smallVisualRoot != null)
        {
            SmallAnimator = smallVisualRoot.GetComponentInChildren<Animator>(true);
            smallRenderers = smallVisualRoot.GetComponentsInChildren<Renderer>(true);
        }

        if (bigVisualRoot != null)
        {
            BigAnimator = bigVisualRoot.GetComponentInChildren<Animator>(true);
            bigRenderers = bigVisualRoot.GetComponentsInChildren<Renderer>(true);
        }
    }

    private void ApplyHitFlash(float amount)
    {
        Renderer[] active = bigVisualRoot != null && bigVisualRoot.gameObject.activeSelf ? bigRenderers : smallRenderers;
        if (active == null) return;

        for (int i = 0; i < active.Length; i++)
        {
            Renderer r = active[i];
            if (r == null) continue;
            if (amount <= 0f)
            {
                r.SetPropertyBlock(null);
            }
            else
            {
                r.GetPropertyBlock(hitFlashBlock);
                hitFlashBlock.SetColor(BaseColorId, hitFlashColor);
                hitFlashBlock.SetColor(ColorId, hitFlashColor);
                r.SetPropertyBlock(hitFlashBlock);
            }
        }
    }

    private void CreateTeaGunVisuals()
    {
        GameObject beamGo = new GameObject("VFX_TeaGunBeam");
        beamGo.transform.SetParent(transform, false);
        teaGunLine = beamGo.AddComponent<LineRenderer>();
        teaGunLine.useWorldSpace = true;
        teaGunLine.numCapVertices = 4;
        teaGunLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        teaGunLine.receiveShadows = false;
        teaGunMat = CreateUnlitMaterial(teaGunBeamColor);
        teaGunLine.material = teaGunMat;
        teaGunLine.enabled = false;

        teaGunImpactGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        teaGunImpactGo.name = "VFX_TeaGunImpact";
        teaGunImpactGo.transform.SetParent(transform, false);
        Collider col = teaGunImpactGo.GetComponent<Collider>();
        if (col != null) Destroy(col);
        Renderer r = teaGunImpactGo.GetComponent<Renderer>();
        if (r != null) r.material = teaGunMat;
        teaGunImpactGo.SetActive(false);
    }

    private GameObject CreateFlatMeshObject(string name, Mesh mesh, Color color, out Material mat)
    {
        if (mesh != null) createdMeshes.Add(mesh);
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        // Transparent, double-sided overlays on the raised floor of the boss room.
        Shader overlay = Shader.Find("Sprites/Default");
        mat = overlay != null ? new Material(overlay) : CreateUnlitMaterial(color);
        SetMaterialColor(mat, color);
        mr.sharedMaterial = mat;
        go.SetActive(false);
        return go;
    }

    private static Material CreateUnlitMaterial(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Standard");
        Material m = new Material(shader);
        SetMaterialColor(m, color);
        return m;
    }

    private static void SetMaterialColor(Material m, Color color)
    {
        if (m == null) return;
        if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, color);
        if (m.HasProperty(ColorId)) m.SetColor(ColorId, color);
        m.color = color;
    }

    private static void SetMaterialAlpha(Material m, float alpha)
    {
        if (m == null) return;
        Color c = m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : m.color;
        c.a = alpha;
        SetMaterialColor(m, c);
    }

    private static Mesh BuildSectorMesh(float arcDegrees, int segments)
    {
        Mesh mesh = new Mesh { name = "AliceSectorMesh" };
        int vCount = segments + 2;
        Vector3[] verts = new Vector3[vCount];
        int[] tris = new int[segments * 3];
        verts[0] = Vector3.zero;
        float halfRad = arcDegrees * 0.5f * Mathf.Deg2Rad;
        for (int i = 0; i <= segments; i++)
        {
            float a = Mathf.Lerp(-halfRad, halfRad, i / (float)segments);
            verts[i + 1] = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            if (i < segments)
            {
                int t = i * 3;
                tris[t] = 0;
                tris[t + 1] = i + 1;
                tris[t + 2] = i + 2;
            }
        }
        mesh.vertices = verts;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        return mesh;
    }

    private static Mesh BuildDiscMesh(int segments)
    {
        return BuildSectorMesh(360f, segments);
    }

    private static Mesh BuildRingMesh(float innerRadius, float outerRadius, int segments)
    {
        Mesh mesh = new Mesh { name = "AliceRingMesh" };
        Vector3[] verts = new Vector3[segments * 2];
        int[] tris = new int[segments * 6];
        for (int i = 0; i < segments; i++)
        {
            float a = (i / (float)segments) * Mathf.PI * 2f;
            float s = Mathf.Sin(a);
            float c = Mathf.Cos(a);
            verts[i * 2] = new Vector3(s * innerRadius, 0f, c * innerRadius);
            verts[i * 2 + 1] = new Vector3(s * outerRadius, 0f, c * outerRadius);

            int next = (i + 1) % segments;
            int t = i * 6;
            tris[t] = i * 2;
            tris[t + 1] = i * 2 + 1;
            tris[t + 2] = next * 2 + 1;
            tris[t + 3] = i * 2;
            tris[t + 4] = next * 2 + 1;
            tris[t + 5] = next * 2;
        }
        mesh.vertices = verts;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        return mesh;
    }
}
