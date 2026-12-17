using System;
using System.Collections.Generic;
using System.Reflection;
using SSMP.Internals;
using SSMP.Util;
using UnityEngine;
using Logger = SSMP.Logging.Logger;
using Object = UnityEngine.Object;

namespace SSMP.Animation.VoidCrest;

/// <summary>
/// Weak-dependency runtime bridge to the optional Abyss Crest (VoidCrest) mod.
/// Performs lazy reflection lookup with zero compile-time dependency so SSMP works cleanly
/// whether VoidCrest is installed, partially installed on one client, or uninstalled later.
/// </summary>
internal static class VoidCrestBridge {
    private const string ModNamespace = "丝之歌虚空纹章";
    private const BindingFlags AnyStatic = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
    private const BindingFlags AnyInstance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    private static readonly Dictionary<string, string> VanillaFallbackClipNames = new() {
        { "Void Throw", "SlashAlt" },
        { "Void Vault", "DownSpikeBounce 1" },
        { "Void Spike", "DownSpikeBounce 2" },
        { "Void Wall", "Wall Slash" },
        { "Void Hook", "DownSpike Antic" },
        { "Void Pull", "Harpoon Dash" },
        { "Void Dive", "DownSpike" },
        { "Void Recoil", "DownSpikeBounce 1" },
        { "Void Gather", "DownSpike Antic" },
        { "Void Impact", "Hop Land" },
        { "Void Rebound", "DownSpikeBounce 1" },
        { "Void Cry", "UpSlash" }
    };

    private static readonly HashSet<string> ArtworkOverrideClips = [
        "Dash Attack Antic",
        "Dash Attack",
        "Dash Attack Recover",
        "Void Gather",
        "Void Dive",
        "Void Impact"
    ];

    private static bool _initialized;
    private static Assembly? _voidCrestAssembly;

    private static Type? _voidMotionType;
    private static MethodInfo? _voidMotionTryGet;

    private static Type? _voidArtworkType;
    private static MethodInfo? _voidArtworkResolve;

    private static Type? _controllerType;
    private static FieldInfo? _controllerAttackField;
    private static FieldInfo? _controllerBlackWavePreField;
    private static FieldInfo? _controllerSurgeField;

    private static Type? _voidSurgeType;
    private static MethodInfo? _voidSurgeHasRoom;
    private static FieldInfo? _voidSurgeWaveField;

    private static Type? _voidWaveProjectileType;
    private static FieldInfo? _voidWaveClipField;

    private static Type? _voidScreamType;
    private static FieldInfo? _voidScreamCryField;

    private static Type? _downSpikeVoidType;
    private static FieldInfo? _downSpikeFocusField;
    private static FieldInfo? _downSpikeFallField;
    private static FieldInfo? _downSpikeCrashField;
    private static FieldInfo? _downSpikeDragoonField;
    private static FieldInfo? _downSpikeBlastsField;

    private static Type? _animatorFixType;
    private static FieldInfo? _animatorFixVoiceField;
    private static FieldInfo? _animatorFixEmergeField;

    private static Type? _animatorFixV2Type;
    private static FieldInfo? _animatorFixV2CutField;

    private static Type? _animatorFixV4Type;
    private static FieldInfo? _animatorFixV4WhipField;
    private static FieldInfo? _animatorFixV4FramesField;
    private static FieldInfo? _animatorFixV4DashField;
    private static FieldInfo? _animatorFixV4BurstField;

    private static Type? _voidCoilType;
    private static FieldInfo? _voidCoilWindField;
    private static FieldInfo? _voidCoilLashField;
    private static FieldInfo? _voidCoilBurstField;

    private static Type? _voidTideType;
    private static FieldInfo? _voidTideSwellField;

    private static Type? _chargeEffectVoidType;
    private static FieldInfo? _chargeBindFramesField;
    private static FieldInfo? _chargeEnterField;
    private static FieldInfo? _chargeLeaveField;

    private static Type? _voidFramesType;
    private static FieldInfo? _voidFramesClutchField;
    private static FieldInfo? _voidFramesSweepField;
    private static FieldInfo? _voidFramesCoilField;

    /// <summary>
    /// Whether the optional VoidCrest mod assembly is loaded in the current process.
    /// </summary>
    public static bool IsInstalled {
        get {
            EnsureInitialized();
            return _voidCrestAssembly != null;
        }
    }

    /// <summary>
    /// Ensures reflection metadata for the optional VoidCrest assembly has been resolved once.
    /// </summary>
    private static void EnsureInitialized() {
        if (_initialized) {
            return;
        }

        _initialized = true;

        try {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies()) {
                var marker = asm.GetType($"{ModNamespace}.VoidCrest", false);
                if (marker == null) {
                    continue;
                }

                _voidCrestAssembly = asm;
                break;
            }

            if (_voidCrestAssembly == null) {
                return;
            }

            _voidMotionType = _voidCrestAssembly.GetType($"{ModNamespace}.VoidMotion", false);
            _voidMotionTryGet = _voidMotionType?.GetMethod("TryGet", AnyStatic);

            _voidArtworkType = _voidCrestAssembly.GetType($"{ModNamespace}.VoidArtwork", false);
            _voidArtworkResolve = _voidArtworkType?.GetMethod("Resolve", AnyInstance);

            _controllerType = _voidCrestAssembly.GetType($"{ModNamespace}.Controller", false);
            _controllerAttackField = _controllerType?.GetField("Attack", AnyStatic);
            _controllerBlackWavePreField = _controllerType?.GetField("BlackWavePre", AnyStatic);
            _controllerSurgeField = _controllerType?.GetField("surge", AnyStatic);

            _voidSurgeType = _voidCrestAssembly.GetType($"{ModNamespace}.VoidSurge", false);
            _voidSurgeHasRoom = _voidSurgeType?.GetMethod("HasRoom", AnyStatic);
            _voidSurgeWaveField = _voidSurgeType?.GetField("wave", AnyStatic);

            _voidWaveProjectileType = _voidCrestAssembly.GetType($"{ModNamespace}.VoidWaveProjectile", false);
            _voidWaveClipField = _voidWaveProjectileType?.GetField("clip", AnyStatic);

            _voidScreamType = _voidCrestAssembly.GetType($"{ModNamespace}.VoidScream", false);
            _voidScreamCryField = _voidScreamType?.GetField("cry", AnyInstance);

            _downSpikeVoidType = _voidCrestAssembly.GetType($"{ModNamespace}.DownSpikeVoid", false);
            _downSpikeFocusField = _downSpikeVoidType?.GetField("focus", AnyInstance);
            _downSpikeFallField = _downSpikeVoidType?.GetField("fall", AnyInstance);
            _downSpikeCrashField = _downSpikeVoidType?.GetField("crash", AnyInstance);
            _downSpikeDragoonField = _downSpikeVoidType?.GetField("dragoon", AnyInstance);
            _downSpikeBlastsField = _downSpikeVoidType?.GetField("blasts", AnyInstance);

            _animatorFixType = _voidCrestAssembly.GetType($"{ModNamespace}.AnimatorFix", false);
            _animatorFixVoiceField = _animatorFixType?.GetField("voice", AnyInstance);
            _animatorFixEmergeField = _animatorFixType?.GetField("emerge", AnyInstance);

            _animatorFixV2Type = _voidCrestAssembly.GetType($"{ModNamespace}.AnimatorFixV2", false);
            _animatorFixV2CutField = _animatorFixV2Type?.GetField("cut", AnyInstance);

            _animatorFixV4Type = _voidCrestAssembly.GetType($"{ModNamespace}.AnimatorFixV4", false);
            _animatorFixV4WhipField = _animatorFixV4Type?.GetField("whip", AnyInstance);
            _animatorFixV4FramesField = _animatorFixV4Type?.GetField("frames", AnyInstance);
            _animatorFixV4DashField = _animatorFixV4Type?.GetField("dash", AnyInstance);
            _animatorFixV4BurstField = _animatorFixV4Type?.GetField("burst", AnyInstance);

            _voidCoilType = _voidCrestAssembly.GetType($"{ModNamespace}.VoidCoil", false);
            _voidCoilWindField = _voidCoilType?.GetField("wind", AnyStatic);
            _voidCoilLashField = _voidCoilType?.GetField("lash", AnyStatic);
            _voidCoilBurstField = _voidCoilType?.GetField("burst", AnyStatic);

            _voidTideType = _voidCrestAssembly.GetType($"{ModNamespace}.VoidTide", false);
            _voidTideSwellField = _voidTideType?.GetField("swell", AnyInstance);

            _chargeEffectVoidType = _voidCrestAssembly.GetType($"{ModNamespace}.ChargeEffectVoid", false);
            _chargeBindFramesField = _chargeEffectVoidType?.GetField("bindFrames", AnyInstance);
            _chargeEnterField = _chargeEffectVoidType?.GetField("enter", AnyInstance);
            _chargeLeaveField = _chargeEffectVoidType?.GetField("leave", AnyInstance);

            _voidFramesType = _voidCrestAssembly.GetType($"{ModNamespace}.VoidFrames", false);
            _voidFramesClutchField = _voidFramesType?.GetField("clutch", AnyStatic);
            _voidFramesSweepField = _voidFramesType?.GetField("sweep", AnyStatic);
            _voidFramesCoilField = _voidFramesType?.GetField("coil", AnyStatic);

            Logger.Info("Detected optional Abyss Crest (VoidCrest) mod; enabled dual-end visual synchronization.");
        } catch (Exception e) {
            Logger.Warn($"Failed to initialize VoidCrest bridge, falling back to vanilla visuals: {e.Message}");
            _voidCrestAssembly = null;
        }
    }

    /// <summary>
    /// Returns whether the given clip name is a custom VoidCrest animation clip name.
    /// </summary>
    public static bool IsVoidCustomClipName(string clipName) {
        return VanillaFallbackClipNames.ContainsKey(clipName);
    }

    /// <summary>
    /// Attempts to resolve an animation clip for a remote player wearing VoidCrest or VoidCrestV1.
    /// Uses VoidCrest's custom VoidArtwork/VoidMotion clips when VoidCrest is installed locally,
    /// and cleanly falls back to an equivalent vanilla clip when VoidCrest is not installed.
    /// </summary>
    public static bool TryResolveClip(
        tk2dSpriteAnimator remoteAnimator,
        string clipName,
        CrestType crestType,
        out tk2dSpriteAnimationClip? clip
    ) {
        clip = null;

        if (!crestType.IsVoidCrest() && !IsVoidCustomClipName(clipName)) {
            return false;
        }

        if (IsInstalled) {
            var hero = HeroController.SilentInstance;
            if (hero != null) {
                try {
                    // For Void form (VoidCrestV1), directly resolve VoidArtwork clips even if the local player
                    // is not currently wearing VoidCrestV1 (VoidMotion.TryGet checks local VoidCrest.Transformed).
                    if (crestType == CrestType.VoidCrestV1 &&
                        ArtworkOverrideClips.Contains(clipName) &&
                        _voidArtworkType != null &&
                        _voidArtworkResolve != null) {
                        var artwork = hero.GetComponent(_voidArtworkType);
                        var localAnimator = hero.GetComponent<tk2dSpriteAnimator>();
                        if (artwork != null && localAnimator != null) {
                            var resolved = _voidArtworkResolve.Invoke(artwork, [localAnimator, clipName]) as tk2dSpriteAnimationClip;
                            if (resolved != null) {
                                clip = resolved;
                                return true;
                            }
                        }
                    }

                    // For custom Void* clip names (Void Throw, Void Hook, Void Pull, Void Cry, Void Wall, etc.),
                    // resolve via VoidMotion.TryGet.
                    if (IsVoidCustomClipName(clipName) && _voidMotionTryGet != null && hero.AnimCtrl != null) {
                        var args = new object?[] { hero.AnimCtrl, clipName, null };
                        if (_voidMotionTryGet.Invoke(null, args) is true && args[2] is tk2dSpriteAnimationClip motionClip) {
                            clip = motionClip;
                            return true;
                        }
                    }
                } catch (Exception e) {
                    Logger.Debug($"VoidCrestBridge.TryResolveClip failed for '{clipName}': {e.Message}");
                }
            }
        }

        // Graceful fallback when VoidCrest is uninstalled or clip resolution returned null
        if (VanillaFallbackClipNames.TryGetValue(clipName, out var fallbackName)) {
            clip = remoteAnimator.GetClipByName(fallbackName);
            return clip != null;
        }

        return false;
    }

    /// <summary>
    /// Determines whether the local player performing a VoidCrestV1 Needle Strike is executing
    /// the grounded Void Surge wave (true) versus the aerial Void Coil tendrils (false).
    /// </summary>
    public static bool ShouldUseVoidSurge() {
        if (!IsInstalled) {
            return false;
        }

        var hero = HeroController.SilentInstance;
        if (hero == null) {
            return false;
        }

        try {
            if (_controllerSurgeField?.GetValue(null) is NailSlash surgeSlash && surgeSlash.IsSlashOut) {
                return true;
            }

            if (_voidSurgeHasRoom != null && _voidSurgeHasRoom.Invoke(null, [hero]) is bool hasRoom) {
                return hasRoom;
            }
        } catch (Exception e) {
            Logger.Debug($"VoidCrestBridge.ShouldUseVoidSurge failed: {e.Message}");
        }

        return hero.cState.onGround;
    }

    /// <summary>
    /// Gets the local HeroController's Attacks/Void container GameObject created by VoidCrest, if present.
    /// </summary>
    public static GameObject? GetLocalVoidAttacksRoot() {
        if (!IsInstalled) {
            return null;
        }

        try {
            if (_controllerAttackField?.GetValue(null) is GameObject cached && cached != null) {
                return cached;
            }
        } catch {
            // Fall through to hierarchy lookup
        }

        var hero = HeroController.SilentInstance;
        if (hero == null) {
            return null;
        }

        return hero.gameObject
            .FindGameObjectInChildren("Attacks")?
            .FindGameObjectInChildren("Void");
    }

    /// <summary>
    /// Gets the local HeroController's Bind Effects container GameObject, if present.
    /// </summary>
    public static GameObject? GetLocalBindEffectsRoot() {
        var hero = HeroController.SilentInstance;
        return hero != null ? hero.gameObject.FindGameObjectInChildren("Bind Effects") : null;
    }

    /// <summary>
    /// Gets the BlackWave (Shade Soul) template GameObject built by VoidCrest, if present.
    /// </summary>
    public static GameObject? GetBlackWavePrefab() {
        if (!IsInstalled) {
            return null;
        }

        try {
            if (_controllerBlackWavePreField?.GetValue(null) is GameObject wave && wave != null) {
                return wave;
            }
        } catch {
            // Fall through to hierarchy lookup
        }

        return GetLocalVoidAttacksRoot()?.FindGameObjectInChildren("BlackWave");
    }

    /// <summary>
    /// Gets the Void Surge (Lost Lace Wave) template prefab, if loaded.
    /// </summary>
    public static GameObject? GetVoidSurgeWavePrefab() {
        if (!IsInstalled) {
            return null;
        }

        try {
            if (_voidSurgeWaveField?.GetValue(null) is GameObject wave && wave != null) {
                return wave;
            }
        } catch {
            // Ignore
        }

        return null;
    }

    /// <summary>
    /// Gets the audio clip played when firing BlackWave (Shade Soul).
    /// </summary>
    public static AudioClip? GetBlackWaveAudioClip() {
        if (!IsInstalled) {
            return null;
        }

        try {
            return _voidWaveClipField?.GetValue(null) as AudioClip;
        } catch {
            return null;
        }
    }

    /// <summary>
    /// Gets the audio clip played when casting Abyss Shriek.
    /// </summary>
    public static AudioClip? GetAbyssShriekAudioClip() {
        if (!IsInstalled || _voidScreamType == null || _voidScreamCryField == null) {
            return null;
        }

        try {
            var root = GetLocalVoidAttacksRoot()?.FindGameObjectInChildren("Abyss Shriek");
            var comp = root != null ? root.GetComponent(_voidScreamType) : null;
            return comp != null ? _voidScreamCryField.GetValue(comp) as AudioClip : null;
        } catch {
            return null;
        }
    }

    /// <summary>
    /// Gets the whip audio clip from a local VoidCrest attack GameObject (Slash, AltSlash, DownSlashVoid, Dash Whip).
    /// </summary>
    public static AudioClip? GetWhipAudioClip(GameObject? localAttackObj, out float startTime) {
        startTime = 0f;
        if (!IsInstalled || localAttackObj == null) {
            return null;
        }

        try {
            if (_animatorFixV2Type != null && _animatorFixV2CutField != null) {
                var v2 = localAttackObj.GetComponent(_animatorFixV2Type);
                if (v2 != null && _animatorFixV2CutField.GetValue(v2) is AudioSource cut && cut != null && cut.clip != null) {
                    startTime = 0.489f;
                    return cut.clip;
                }
            }

            if (_animatorFixType != null && _animatorFixVoiceField != null) {
                var v1 = localAttackObj.GetComponent(_animatorFixType);
                if (v1 != null && _animatorFixVoiceField.GetValue(v1) is AudioSource voice && voice != null && voice.clip != null) {
                    return voice.clip;
                }
            }

            if (_animatorFixV4Type != null && _animatorFixV4WhipField != null) {
                var v4 = localAttackObj.GetComponent(_animatorFixV4Type);
                if (v4 != null && _animatorFixV4WhipField.GetValue(v4) is AudioSource whip && whip != null && whip.clip != null) {
                    startTime = 0.489f;
                    return whip.clip;
                }
            }
        } catch {
            // Ignore
        }

        return null;
    }

    /// <summary>
    /// Gets the emerge audio clip from a local VoidCrest whip attack, if available.
    /// </summary>
    public static AudioClip? GetWhipEmergeAudioClip(GameObject? localAttackObj) {
        if (!IsInstalled || localAttackObj == null || _animatorFixType == null || _animatorFixEmergeField == null) {
            return null;
        }

        try {
            var comp = localAttackObj.GetComponent(_animatorFixType);
            return comp != null ? _animatorFixEmergeField.GetValue(comp) as AudioClip : null;
        } catch {
            return null;
        }
    }

    /// <summary>
    /// Gets the sprite frames and audio clips used by Void Charge (VoidCrestV1 dash attack).
    /// </summary>
    public static bool TryGetVoidChargeAssets(out Sprite[]? frames, out AudioClip? dashAudio, out AudioClip? burstAudio) {
        frames = null;
        dashAudio = null;
        burstAudio = null;

        if (!IsInstalled || _animatorFixV4Type == null) {
            return false;
        }

        try {
            var chargeObj = GetLocalVoidAttacksRoot()?.FindGameObjectInChildren("Void Charge");
            var comp = chargeObj != null ? chargeObj.GetComponent(_animatorFixV4Type) : null;
            if (comp == null) {
                return false;
            }

            frames = _animatorFixV4FramesField?.GetValue(comp) as Sprite[];
            dashAudio = _animatorFixV4DashField?.GetValue(comp) as AudioClip;
            burstAudio = _animatorFixV4BurstField?.GetValue(comp) as AudioClip;
            return frames != null && frames.Length > 0;
        } catch {
            return false;
        }
    }

    /// <summary>
    /// Gets the audio clips and dragoon blast animator controller from Descending Void (DownSpikeVoid).
    /// </summary>
    public static bool TryGetDescendingVoidAssets(
        out AudioClip? focusAudio,
        out AudioClip? fallAudio,
        out AudioClip? crashAudio,
        out RuntimeAnimatorController? dragoonController,
        out Sprite[]? blastSprites
    ) {
        focusAudio = null;
        fallAudio = null;
        crashAudio = null;
        dragoonController = null;
        blastSprites = null;

        if (!IsInstalled || _downSpikeVoidType == null) {
            return false;
        }

        try {
            var diveObj = GetLocalVoidAttacksRoot()?.FindGameObjectInChildren("Descending Void");
            var comp = diveObj != null ? diveObj.GetComponent(_downSpikeVoidType) : null;
            if (comp == null) {
                return false;
            }

            focusAudio = _downSpikeFocusField?.GetValue(comp) as AudioClip;
            fallAudio = _downSpikeFallField?.GetValue(comp) as AudioClip;
            crashAudio = _downSpikeCrashField?.GetValue(comp) as AudioClip;
            dragoonController = _downSpikeDragoonField?.GetValue(comp) as RuntimeAnimatorController;
            blastSprites = _downSpikeBlastsField?.GetValue(comp) as Sprite[];
            return true;
        } catch {
            return false;
        }
    }

    /// <summary>
    /// Gets the Void Surge swell audio clip from VoidTide, if available.
    /// </summary>
    public static AudioClip? GetVoidSurgeAudioClip() {
        if (!IsInstalled || _voidTideType == null || _voidTideSwellField == null) {
            return null;
        }

        try {
            var surgeObj = GetLocalVoidAttacksRoot()?.FindGameObjectInChildren("Void Surge");
            var tide = surgeObj != null ? surgeObj.GetComponentInChildren(_voidTideType, true) : null;
            return tide != null ? _voidTideSwellField.GetValue(tide) as AudioClip : null;
        } catch {
            return null;
        }
    }

    /// <summary>
    /// Gets audio clips for Void Coil (aerial Void form Needle Strike).
    /// </summary>
    public static void GetVoidCoilAudio(out AudioClip? wind, out AudioClip? lash, out AudioClip? burst) {
        wind = null;
        lash = null;
        burst = null;

        if (!IsInstalled) {
            return;
        }

        try {
            wind = _voidCoilWindField?.GetValue(null) as AudioClip;
            lash = _voidCoilLashField?.GetValue(null) as AudioClip;
            burst = _voidCoilBurstField?.GetValue(null) as AudioClip;
        } catch {
            // Ignore
        }
    }

    /// <summary>
    /// Gets the VoidFrames sprite strips (clutch / sweep / coil) loaded by VoidCrest, if available.
    /// </summary>
    public static Sprite[]? GetVoidFramesStrip(string kind) {
        if (!IsInstalled) {
            return null;
        }

        try {
            return kind switch {
                "clutch" => _voidFramesClutchField?.GetValue(null) as Sprite[],
                "sweep" => _voidFramesSweepField?.GetValue(null) as Sprite[],
                "coil" => _voidFramesCoilField?.GetValue(null) as Sprite[],
                _ => null
            };
        } catch {
            return null;
        }
    }

    /// <summary>
    /// Gets the VoidBind arm sprite frames and form transition audio clips from ChargeEffectVoid.
    /// </summary>
    public static void GetChargeEffectAssets(
        out Sprite[]? bindFrames,
        out AudioClip? enterClip,
        out AudioClip? leaveClip
    ) {
        bindFrames = null;
        enterClip = null;
        leaveClip = null;

        if (!IsInstalled || _chargeEffectVoidType == null) {
            return;
        }

        var hero = HeroController.SilentInstance;
        if (hero == null) {
            return;
        }

        try {
            var comp = hero.GetComponent(_chargeEffectVoidType);
            if (comp == null) {
                return;
            }

            bindFrames = _chargeBindFramesField?.GetValue(comp) as Sprite[];
            enterClip = _chargeEnterField?.GetValue(comp) as AudioClip;
            leaveClip = _chargeLeaveField?.GetValue(comp) as AudioClip;
        } catch {
            // Ignore
        }
    }

    /// <summary>
    /// Strips all VoidCrest gameplay scripts, enemy damagers, camera shakes, FSMs, and colliders
    /// from a cloned visual GameObject hierarchy so remote effects are purely visual and never
    /// interfere with local HeroController state, physics, time scale, or enemy damage.
    /// </summary>
    public static void StripUnsafeComponents(GameObject root, bool stripColliders = true) {
        EnsureInitialized();

        var components = root.GetComponentsInChildren<Component>(true);
        foreach (var comp in components) {
            if (comp == null) {
                continue;
            }

            var type = comp.GetType();
            if (_voidCrestAssembly != null && type.Assembly == _voidCrestAssembly) {
                Object.DestroyImmediate(comp);
                continue;
            }

            if (comp is DamageEnemies or NailAttackBase or HeroDownAttack or NailSlashTerrainThunk
                or CameraControlAnimationEvents or PlayMakerFSM or Rigidbody2D) {
                Object.DestroyImmediate(comp);
                continue;
            }

            if (stripColliders && comp is Collider2D col) {
                col.enabled = false;
            }
        }
    }
}
