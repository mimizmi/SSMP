using System.Collections.Generic;
using SSMP.Internals;
using SSMP.Util;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SSMP.Animation.VoidCrest;

/// <summary>
/// Manages the Abyss Crest (VoidCrest / VoidCrestV1) body appearance on a remote player object:
/// black-thread ink coating, Void form silhouette blackout, subtle glowing Void eyes,
/// ambient abyssal particles, and dark afterimage trails during dashes/dives.
/// Restores the remote player cleanly when switching to any vanilla crest or recycling.
/// </summary>
internal class RemoteVoidAppearance : MonoBehaviour {
    private static readonly int BlackThreadAmountId = Shader.PropertyToID("_BlackThreadAmount");
    private const string BlackThreadKeyword = "BLACKTHREAD";
    private const string AmbientParticlesName = "Remote Void Particles";
    private const string EyeGlowObjectName = "Remote Void Eyes";

    private static Sprite? _softEyeSprite;

    private CrestType _crestType = CrestType.Hunter;
    private bool _wasTransformed;
    private float _coating;
    private float _depth;
    private bool _addedKeyword;
    private bool _appliedTint;

    private MeshRenderer? _meshRenderer;
    private tk2dSprite? _sprite;
    private tk2dSpriteAnimator? _animator;
    private MaterialPropertyBlock? _propertyBlock;

    private GameObject? _ambientParticlesObj;
    private ParticleSystem? _ambientParticles;

    private GameObject? _eyeRoot;
    private SpriteRenderer? _leftEye;
    private SpriteRenderer? _rightEye;

    private float _nextEchoTime;
    private readonly List<EchoState> _activeEchoes = [];

    private sealed class EchoState {
        public GameObject Obj = null!;
        public tk2dSprite Sprite = null!;
        public float Age;
        public float Duration;
    }

    /// <summary>
    /// Updates or attaches/detaches the VoidCrest appearance component for a remote player object.
    /// </summary>
    public static void ApplyCrest(GameObject? playerObject, CrestType crestType, bool playTransitionAudio = true) {
        if (playerObject == null) {
            return;
        }

        var existing = playerObject.GetComponent<RemoteVoidAppearance>();
        if (!crestType.IsVoidCrest()) {
            if (existing != null) {
                existing.SetCrest(crestType, playTransitionAudio);
            }

            return;
        }

        if (existing == null) {
            existing = playerObject.AddComponent<RemoteVoidAppearance>();
        }

        existing.SetCrest(crestType, playTransitionAudio);
    }

    /// <summary>
    /// Immediately restores and strips the Void appearance state from a remote player object (e.g. on recycle).
    /// </summary>
    public static void ResetOnPlayer(GameObject? playerObject) {
        if (playerObject == null) {
            return;
        }

        var comp = playerObject.GetComponent<RemoteVoidAppearance>();
        if (comp != null) {
            comp.RestoreImmediately();
            Destroy(comp);
        }
    }

    private void Awake() {
        _meshRenderer = GetComponent<MeshRenderer>();
        _sprite = GetComponent<tk2dSprite>();
        _animator = GetComponent<tk2dSpriteAnimator>();
        _propertyBlock = new MaterialPropertyBlock();
    }

    /// <summary>
    /// Sets the remote player's current crest type and handles transformation transition effects.
    /// </summary>
    public void SetCrest(CrestType crestType, bool playTransitionAudio) {
        var nowTransformed = crestType == CrestType.VoidCrestV1;
        var changedForm = _crestType.IsVoidCrest() && crestType.IsVoidCrest() && _wasTransformed != nowTransformed;

        _crestType = crestType;

        if (!crestType.IsVoidCrest()) {
            // Smoothly fade out coating in LateUpdate, or restore immediately if inactive
            if (!isActiveAndEnabled) {
                RestoreImmediately();
            }

            _wasTransformed = false;
            return;
        }

        // First equip while spawning: snap coating/depth immediately so player doesn't flash white on spawn
        if (!playTransitionAudio) {
            _coating = 1f;
            _depth = nowTransformed ? 1f : 0f;
        }

        if (changedForm) {
            if (playTransitionAudio) {
                VoidCrestBridge.GetChargeEffectAssets(out _, out var enterClip, out var leaveClip);
                var clip = nowTransformed ? enterClip : leaveClip;
                if (clip != null) {
                    AudioUtil.PlayAudio(clip, gameObject);
                }
            }

            if (nowTransformed) {
                EmitBurst(16);
            }
        }

        _wasTransformed = nowTransformed;
    }

    private void LateUpdate() {
        UpdateEchoes(Time.deltaTime);

        if (_meshRenderer == null || _sprite == null || _propertyBlock == null) {
            return;
        }

        var equipped = _crestType.IsVoidCrest();
        var targetCoating = equipped ? 1f : 0f;

        if (!equipped && _coating <= 0f) {
            RestoreImmediately();
            enabled = false;
            return;
        }

        enabled = true;

        var dt = Mathf.Min(0.05f, Time.deltaTime);
        _coating = Mathf.MoveTowards(_coating, targetCoating, dt / 0.36f);
        if (_coating <= 0f) {
            RestoreImmediately();
            return;
        }

        var clipName = _animator != null && _animator.CurrentClip != null ? _animator.CurrentClip.name : null;
        var isBinding = clipName != null && (clipName.StartsWith("BindCharge") || clipName.StartsWith("BindBurst"));
        var transformed = _crestType == CrestType.VoidCrestV1;

        var targetDepth = transformed || isBinding ? 1f : 0f;
        var depthDuration = transformed || isBinding ? 0.56f : 0.69f;
        _depth = Mathf.MoveTowards(_depth, targetDepth, dt / depthDuration);

        var mix = Mathf.SmoothStep(0f, 1f, _coating);

        // Apply BLACKTHREAD shader keyword and _BlackThreadAmount property block (matches ChargeEffectVoid)
        if (_meshRenderer.sharedMaterial != null && !_meshRenderer.sharedMaterial.IsKeywordEnabled(BlackThreadKeyword)) {
            _sprite.EnableKeyword(BlackThreadKeyword);
            _addedKeyword = true;
        }

        _meshRenderer.GetPropertyBlock(_propertyBlock);
        _propertyBlock.SetFloat(BlackThreadAmountId, 0.88f * mix);
        _meshRenderer.SetPropertyBlock(_propertyBlock);

        // Apply body darkening shade: 0.73 in normal VoidCrest, 0.008 pitch-black in VoidCrestV1
        var depthCurve = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.89f, 1f, _depth));
        var shade = Mathf.Lerp(0.73f, 0.008f, depthCurve);
        var tint = Color.Lerp(Color.white, new Color(shade, shade, shade, 1f), mix);
        var currentColor = _sprite.color;
        tint.a = currentColor.a;
        if (currentColor != tint) {
            _sprite.color = tint;
        }

        _appliedTint = true;

        // Ambient void particles
        UpdateAmbientParticles(equipped, transformed, clipName);

        // Glowing Void eyes in Void form
        UpdateVoidEyes(transformed, mix, depthCurve, currentColor.a);

        // Echo afterimages during high-speed Void moves
        UpdateTrailSpawning(equipped, transformed, clipName);
    }

    private void UpdateAmbientParticles(bool equipped, bool transformed, string? clipName) {
        if (!equipped) {
            if (_ambientParticles != null && _ambientParticles.isEmitting) {
                _ambientParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }

            return;
        }

        EnsureAmbientParticles();
        if (_ambientParticles == null) {
            return;
        }

        var emission = _ambientParticles.emission;
        var isSpecialMove = clipName is "Taunt" or "Taunt Rings" or "Super Jump Antic" or "Super Jump Loop"
            or "Void Dive" or "Void Gather" or "BindCharge Ground" or "BindCharge Air";

        var rate = transformed
            ? (isSpecialMove ? 26f : 14f)
            : (isSpecialMove ? 14f : 5f);

        emission.rateOverTime = rate;

        if (!_ambientParticles.isPlaying) {
            _ambientParticles.Play(true);
        }
    }

    private void EnsureAmbientParticles() {
        if (_ambientParticles != null) {
            return;
        }

        var localBindEffects = VoidCrestBridge.GetLocalBindEffectsRoot();
        var localPtVoid = localBindEffects?.FindGameObjectInChildren("Pt Void");
        if (localPtVoid == null) {
            return;
        }

        var effectsParent = gameObject.FindGameObjectInChildren("Effects");
        var parent = effectsParent != null ? effectsParent.transform : transform;

        _ambientParticlesObj = Object.Instantiate(localPtVoid, parent);
        _ambientParticlesObj.name = AmbientParticlesName;
        VoidCrestBridge.StripUnsafeComponents(_ambientParticlesObj);
        _ambientParticlesObj.transform.localPosition = Vector3.zero;
        _ambientParticlesObj.transform.localScale = Vector3.one;
        _ambientParticlesObj.SetActive(true);

        _ambientParticles = _ambientParticlesObj.GetComponent<ParticleSystem>();
        if (_ambientParticles != null) {
            var main = _ambientParticles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
        }
    }

    private void EmitBurst(int count) {
        EnsureAmbientParticles();
        if (_ambientParticles != null) {
            _ambientParticles.Emit(count);
        }
    }

    private void UpdateVoidEyes(bool transformed, float mix, float depthCurve, float spriteAlpha) {
        var visible = transformed && depthCurve > 0.25f && _meshRenderer != null && _meshRenderer.enabled && spriteAlpha > 0.05f;
        if (!visible) {
            if (_eyeRoot != null && _eyeRoot.activeSelf) {
                _eyeRoot.SetActive(false);
            }

            return;
        }

        EnsureEyeGlow();
        if (_eyeRoot == null || _leftEye == null || _rightEye == null) {
            return;
        }

        if (!_eyeRoot.activeSelf) {
            _eyeRoot.SetActive(true);
        }

        var alpha = Mathf.Clamp01(mix * depthCurve * spriteAlpha * 0.92f);
        var eyeColor = new Color(0.95f, 0.97f, 1f, alpha);
        _leftEye.color = eyeColor;
        _rightEye.color = eyeColor;

        if (_meshRenderer != null) {
            var layer = _meshRenderer.sortingLayerID;
            var order = _meshRenderer.sortingOrder + 2;
            _leftEye.sortingLayerID = layer;
            _leftEye.sortingOrder = order;
            _rightEye.sortingLayerID = layer;
            _rightEye.sortingOrder = order;
        }
    }

    private void EnsureEyeGlow() {
        if (_eyeRoot != null) {
            return;
        }

        _softEyeSprite ??= CreateSoftEyeSprite();

        _eyeRoot = new GameObject(EyeGlowObjectName);
        _eyeRoot.transform.SetParent(transform, false);
        // Positioned at Hornet's mask eye level in local player space (mirrors automatically with localScale.x)
        _eyeRoot.transform.localPosition = new Vector3(-0.08f, 0.56f, -0.02f);

        _leftEye = CreateEyeRenderer(_eyeRoot.transform, "Near Eye", new Vector3(-0.11f, 0f, 0f), new Vector3(0.11f, 0.16f, 1f), -8f);
        _rightEye = CreateEyeRenderer(_eyeRoot.transform, "Far Eye", new Vector3(0.10f, 0.01f, 0f), new Vector3(0.095f, 0.145f, 1f), 6f);
    }

    private static SpriteRenderer CreateEyeRenderer(Transform parent, string name, Vector3 pos, Vector3 scale, float zRot) {
        var obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.transform.localPosition = pos;
        obj.transform.localScale = scale;
        obj.transform.localRotation = Quaternion.Euler(0f, 0f, zRot);

        var sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = _softEyeSprite;
        sr.color = Color.white;
        return sr;
    }

    private static Sprite CreateSoftEyeSprite() {
        const int size = 32;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var pixels = new Color32[size * size];
        var half = (size - 1) * 0.5f;

        for (var y = 0; y < size; y++) {
            for (var x = 0; x < size; x++) {
                var dx = (x - half) / half;
                var dy = (y - half) / half;
                var d = Mathf.Sqrt(dx * dx + dy * dy);
                var core = Mathf.Clamp01(1f - Mathf.InverseLerp(0.25f, 0.92f, d));
                var alpha = (byte) Mathf.RoundToInt(core * core * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    private void UpdateTrailSpawning(bool equipped, bool transformed, string? clipName) {
        if (!equipped || clipName == null || _sprite == null || _meshRenderer == null || !_meshRenderer.enabled) {
            return;
        }

        var shouldTrail = clipName is "Dash" or "Air Dash" or "Sprint" or "Sprint Lv2" or "Sprint Lv3"
            or "Void Dive" or "Void Pull" or "Dash Attack" or "Silk Charge" or "Silk Charge Zap"
            or "Super Jump Loop";

        if (!shouldTrail) {
            return;
        }

        var interval = transformed ? 0.045f : 0.07f;
        if (Time.time < _nextEchoTime) {
            return;
        }

        _nextEchoTime = Time.time + interval;
        SpawnEcho(transformed);
    }

    private void SpawnEcho(bool transformed) {
        if (_sprite == null || _sprite.Collection == null || _activeEchoes.Count >= 8) {
            return;
        }

        var echoObj = new GameObject("Remote Void Echo");
        echoObj.transform.position = transform.position + new Vector3(0f, 0f, 0.03f);
        echoObj.transform.rotation = transform.rotation;
        echoObj.transform.localScale = transform.lossyScale;

        var echoSprite = tk2dSprite.AddComponent(echoObj, _sprite.Collection, _sprite.spriteId);
        echoSprite.color = new Color(0.01f, 0.01f, 0.01f, transformed ? 0.52f : 0.32f);

        if (echoObj.TryGetComponent<MeshRenderer>(out var echoRenderer) && _meshRenderer != null) {
            echoRenderer.sortingLayerID = _meshRenderer.sortingLayerID;
            echoRenderer.sortingOrder = _meshRenderer.sortingOrder - 1;
        }

        _activeEchoes.Add(new EchoState {
            Obj = echoObj,
            Sprite = echoSprite,
            Age = 0f,
            Duration = transformed ? 0.24f : 0.16f
        });
    }

    private void UpdateEchoes(float dt) {
        for (var i = _activeEchoes.Count - 1; i >= 0; i--) {
            var echo = _activeEchoes[i];
            if (echo.Obj == null) {
                _activeEchoes.RemoveAt(i);
                continue;
            }

            echo.Age += dt;
            if (echo.Age >= echo.Duration) {
                Object.Destroy(echo.Obj);
                _activeEchoes.RemoveAt(i);
                continue;
            }

            var t = 1f - echo.Age / echo.Duration;
            var c = echo.Sprite.color;
            c.a = t * 0.48f;
            echo.Sprite.color = c;
        }
    }

    private void ClearEchoes() {
        for (var i = 0; i < _activeEchoes.Count; i++) {
            if (_activeEchoes[i].Obj != null) {
                Object.Destroy(_activeEchoes[i].Obj);
            }
        }

        _activeEchoes.Clear();
    }

    /// <summary>
    /// Immediately restores all shader/tint properties and destroys spawned visual children.
    /// </summary>
    public void RestoreImmediately() {
        _coating = 0f;
        _depth = 0f;
        _wasTransformed = false;

        if (_meshRenderer != null && _propertyBlock != null) {
            _meshRenderer.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetFloat(BlackThreadAmountId, 0f);
            _meshRenderer.SetPropertyBlock(_propertyBlock);
        }

        if (_sprite != null) {
            if (_addedKeyword) {
                _sprite.DisableKeyword(BlackThreadKeyword);
                _addedKeyword = false;
            }

            if (_appliedTint) {
                var c = _sprite.color;
                _sprite.color = new Color(1f, 1f, 1f, c.a);
                _appliedTint = false;
            }
        }

        if (_ambientParticlesObj != null) {
            Object.Destroy(_ambientParticlesObj);
            _ambientParticlesObj = null;
            _ambientParticles = null;
        }

        if (_eyeRoot != null) {
            Object.Destroy(_eyeRoot);
            _eyeRoot = null;
            _leftEye = null;
            _rightEye = null;
        }

        ClearEchoes();
    }

    private void OnDisable() {
        RestoreImmediately();
    }

    private void OnDestroy() {
        RestoreImmediately();
    }
}
