using System;
using System.Collections;
using System.Collections.Generic;
using GlobalSettings;
using SSMP.Animation.Effects;
using SSMP.Internals;
using SSMP.Util;
using UnityEngine;
using Logger = SSMP.Logging.Logger;
using Object = UnityEngine.Object;

namespace SSMP.Animation.VoidCrest;

/// <summary>
/// Pure-visual remote player effect reproduction for the optional Abyss Crest (VoidCrest / VoidCrestV1) mod.
/// Clones visual-only assets from the local HeroController when VoidCrest is installed, stripping all
/// gameplay/damage/camera/time-scale scripts, and gracefully returns false when VoidCrest is not installed
/// so callers fall back cleanly to vanilla SSMP visuals.
/// </summary>
internal static class VoidCrestEffects {
    private const string DiveTrailObjectName = "Remote Void Dive Trail";
    private const string VoidBindArmsObjectName = "Remote Void Bind Arms";
    private const string VoidBindSilkName = "Void_Bind_antic_silk";
    private const string VoidHealParticlesName = "Pt Heal Void";
    private const string VoidHealAnimName = "Heal Anim Void";
    private const string VoidParticlesName = "Pt Void";

    private static readonly Color VoidInkColor = new(0.015f, 0.015f, 0.015f, 1f);

    /// <summary>
    /// Plays a VoidCrest or VoidCrestV1 slash attack visual on a remote player.
    /// Returns false if VoidCrest is not installed locally so the caller can fall back to Hunter crest visuals.
    /// </summary>
    public static bool PlaySlash(
        GameObject playerObject,
        SlashBase.SlashType type,
        CrestType crestType,
        ISet<SlashBase.SlashEffect> slashEffects,
        Action<GameObject>? configurePvpHitbox = null
    ) {
        if (!VoidCrestBridge.IsInstalled) {
            return false;
        }

        var localVoidRoot = VoidCrestBridge.GetLocalVoidAttacksRoot();
        if (localVoidRoot == null) {
            return false;
        }

        var longclaw = slashEffects.Contains(SlashBase.SlashEffect.Longclaw);

        if (crestType == CrestType.VoidCrestV1) {
            switch (type) {
                case SlashBase.SlashType.Normal:
                case SlashBase.SlashType.NormalAlt:
                    PlayBlackWave(playerObject, longclaw, configurePvpHitbox);
                    return true;
                case SlashBase.SlashType.Up:
                    PlayAbyssShriek(playerObject, localVoidRoot, longclaw, configurePvpHitbox);
                    return true;
                case SlashBase.SlashType.Wall:
                    PlayWallTendrils(playerObject, localVoidRoot, longclaw);
                    return true;
                case SlashBase.SlashType.Dash:
                case SlashBase.SlashType.DashAlt:
                    PlayVoidCharge(playerObject);
                    return true;
                case SlashBase.SlashType.Down:
                case SlashBase.SlashType.DownAlt:
                case SlashBase.SlashType.DownSpike:
                    // Descending Void is driven by VoidGather / VoidDive / VoidImpact clips
                    return true;
                default:
                    return false;
            }
        }

        // Normal form (CrestType.VoidCrest)
        switch (type) {
            case SlashBase.SlashType.Normal:
                PlayClonedWhip(playerObject, localVoidRoot, "Slash", 1.2f, 0.48f, longclaw, vertical: false);
                return true;
            case SlashBase.SlashType.NormalAlt:
                PlayClonedWhip(playerObject, localVoidRoot, "AltSlash", 1.25f, 0.48f, longclaw, vertical: false);
                return true;
            case SlashBase.SlashType.Up:
                PlayAbyssBall(playerObject, localVoidRoot, "UpSlash", 0.29f, 2.5f, 0.48f, longclaw, vertical: true);
                return true;
            case SlashBase.SlashType.Down:
            case SlashBase.SlashType.DownAlt:
            case SlashBase.SlashType.DownSpike:
                PlayClonedWhip(playerObject, localVoidRoot, "DownSlashVoid", 1.15f, 0.48f, longclaw, vertical: false);
                return true;
            case SlashBase.SlashType.Wall:
                PlayWallTendrils(playerObject, localVoidRoot, longclaw);
                return true;
            case SlashBase.SlashType.Dash:
            case SlashBase.SlashType.DashAlt:
                PlayClonedWhip(playerObject, localVoidRoot, "Dash Whip", 1.2f, 0.52f, longclaw, vertical: false);
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Plays a VoidCrest or VoidCrestV1 Needle Strike (charged slash) visual on a remote player.
    /// Returns false if VoidCrest is not installed locally.
    /// </summary>
    public static bool PlayNeedleStrike(
        GameObject playerObject,
        CrestType crestType,
        ISet<SlashBase.SlashEffect> slashEffects
    ) {
        if (!VoidCrestBridge.IsInstalled) {
            return false;
        }

        var localVoidRoot = VoidCrestBridge.GetLocalVoidAttacksRoot();
        if (localVoidRoot == null) {
            return false;
        }

        var longclaw = slashEffects.Contains(SlashBase.SlashEffect.Longclaw);

        if (crestType == CrestType.VoidCrestV1) {
            if (slashEffects.Contains(SlashBase.SlashEffect.VoidSurge)) {
                PlayVoidSurge(playerObject);
            } else {
                PlayVoidCoil(playerObject);
            }

            return true;
        }

        PlayAbyssBall(playerObject, localVoidRoot, "Charge Slash Void", 0f, 1.2f, 0.85f, longclaw, vertical: false);
        return true;
    }

    /// <summary>
    /// Plays the Descending Void dive phase effects (Gather, Dive, or Impact) for a remote VoidCrestV1 player.
    /// </summary>
    public static void PlayVoidDivePhase(GameObject playerObject, VoidDivePhase phase) {
        if (!VoidCrestBridge.IsInstalled) {
            return;
        }

        VoidCrestBridge.TryGetDescendingVoidAssets(
            out var focusAudio,
            out var fallAudio,
            out var crashAudio,
            out var dragoonController,
            out var blastSprites
        );

        var effectsParent = GetOrCreateChild(playerObject, "Effects");

        switch (phase) {
            case VoidDivePhase.Gather:
                PlayAudioAt(focusAudio, playerObject.transform.position, 0.7f);
                SpawnVoidFramesBurst(playerObject.transform.position, "clutch", 1.0f, 0.25f);
                break;

            case VoidDivePhase.Dive:
                PlayAudioAt(fallAudio, playerObject.transform.position, 0.75f);
                StartDiveTrail(playerObject, effectsParent, blastSprites);
                break;

            case VoidDivePhase.Impact:
                StopDiveTrail(effectsParent);
                PlayAudioAt(crashAudio, playerObject.transform.position, 0.85f);
                SpawnDragoonBlast(playerObject, dragoonController, blastSprites);
                break;
        }
    }

    /// <summary>
    /// Plays a subtle void tendril burst for Void Pull / Vault / Spike movements on normal VoidCrest.
    /// </summary>
    public static void PlayVoidMovementBurst(GameObject playerObject, bool isVaultOrSpike) {
        if (!VoidCrestBridge.IsInstalled) {
            return;
        }

        SpawnVoidFramesBurst(
            playerObject.transform.position,
            isVaultOrSpike ? "sweep" : "clutch",
            isVaultOrSpike ? 1.15f : 0.85f,
            0.26f
        );
    }

    /// <summary>
    /// Plays the VoidCrest Bind start effect (black antic silk, Void Bind arms, and Pt Void swirl).
    /// Returns true if VoidCrest bind visuals were available and played.
    /// </summary>
    public static bool PlayVoidBindStart(GameObject playerObject, GameObject bindEffects) {
        if (!VoidCrestBridge.IsInstalled) {
            return false;
        }

        var localBindEffects = VoidCrestBridge.GetLocalBindEffectsRoot();
        if (localBindEffects == null) {
            return false;
        }

        var playedAny = false;

        var antic = GetOrCloneChild(bindEffects, localBindEffects, VoidBindSilkName);
        if (antic != null) {
            antic.SetActive(false);
            antic.SetActive(true);
            playedAny = true;
        }

        var ptVoid = GetOrCloneChild(bindEffects, localBindEffects, VoidParticlesName);
        if (ptVoid != null) {
            ptVoid.SetActive(true);
            var ps = ptVoid.GetComponent<ParticleSystem>();
            if (ps != null) {
                ps.Clear();
                ps.Play(true);
            }

            playedAny = true;
        }

        // Play VoidBind arm animation frames if loaded
        VoidCrestBridge.GetChargeEffectAssets(out var bindFrames, out _, out _);
        if (bindFrames != null && bindFrames.Length > 0) {
            MonoBehaviourUtil.Instance.StartCoroutine(PlayBindArmsRoutine(playerObject, bindEffects, bindFrames));
            playedAny = true;
        }

        return playedAny;
    }

    /// <summary>
    /// Plays the VoidCrest Bind completion burst (black Pt Heal Void + dark Heal Anim Void).
    /// Returns true if VoidCrest bind burst visuals were available and played.
    /// </summary>
    public static bool PlayVoidBindBurst(GameObject playerObject, GameObject bindEffects) {
        if (!VoidCrestBridge.IsInstalled) {
            return false;
        }

        var localBindEffects = VoidCrestBridge.GetLocalBindEffectsRoot();
        if (localBindEffects == null) {
            return false;
        }

        StopVoidBindEffects(bindEffects);

        var playedAny = false;

        var ptHealVoid = GetOrCloneChild(bindEffects, localBindEffects, VoidHealParticlesName);
        if (ptHealVoid != null) {
            ptHealVoid.SetActive(true);
            var ps = ptHealVoid.GetComponent<ParticleSystem>();
            if (ps != null) {
                ps.Play(true);
            }

            playedAny = true;
        }

        var healAnimVoid = GetOrCloneChild(bindEffects, localBindEffects, VoidHealAnimName);
        if (healAnimVoid != null) {
            healAnimVoid.SetActive(false);
            healAnimVoid.SetActive(true);
            playedAny = true;
        }

        return playedAny;
    }

    /// <summary>
    /// Stops any active VoidCrest bind antic / arms / particle effects on a remote player's Bind Effects container.
    /// </summary>
    public static void StopVoidBindEffects(GameObject bindEffects) {
        var antic = bindEffects.FindGameObjectInChildren(VoidBindSilkName);
        if (antic != null) {
            antic.SetActive(false);
        }

        var ptVoid = bindEffects.FindGameObjectInChildren(VoidParticlesName);
        if (ptVoid != null) {
            var ps = ptVoid.GetComponent<ParticleSystem>();
            if (ps != null) {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            ptVoid.SetActive(false);
        }

        var bindArms = bindEffects.FindGameObjectInChildren(VoidBindArmsObjectName);
        if (bindArms != null) {
            bindArms.SetActive(false);
        }
    }

    /// <summary>
    /// Applies reversible pitch-black Void ink tinting to a remote player's Silk Skill visual hierarchy
    /// when in Void form (VoidCrestV1), and restores all original colors when using any other crest.
    /// Works even if VoidCrest is not installed locally so remote players remain visually consistent.
    /// </summary>
    public static void ApplyVoidSilkTint(GameObject? effectRoot, bool isVoidTransformed) {
        if (effectRoot == null) {
            return;
        }

        var tintState = effectRoot.GetComponent<VoidSilkTintState>();
        if (!isVoidTransformed) {
            if (tintState != null) {
                tintState.Restore();
            }

            return;
        }

        if (tintState == null) {
            tintState = effectRoot.AddComponent<VoidSilkTintState>();
        }

        tintState.ApplyVoidInk();
    }

    /// <summary>
    /// Spawns a dark abyssal accent burst on a remote player casting a Silk Skill in Void form (VoidCrestV1),
    /// e.g. a dark vortex pulse for Void Storm or dark void slash burst for Cross Stitch / Sharp Dart.
    /// </summary>
    public static void PlayVoidSilkAccent(GameObject playerObject, string framesKind, float scale, float duration) {
        if (!VoidCrestBridge.IsInstalled) {
            return;
        }

        SpawnVoidFramesBurst(playerObject.transform.position, framesKind, scale, duration);
    }

    #region Private Attack Implementations

    private static void PlayClonedWhip(
        GameObject playerObject,
        GameObject localVoidRoot,
        string attackName,
        float animatorSpeed,
        float lifetime,
        bool longclaw,
        bool vertical
    ) {
        var template = localVoidRoot.FindGameObjectInChildren(attackName);
        if (template == null) {
            return;
        }

        var attacksParent = GetOrCreateChild(playerObject, "Attacks");
        var clone = Object.Instantiate(template, attacksParent.transform);
        clone.name = $"Remote Void {attackName}";

        // Extract audio before stripping components
        var whipClip = VoidCrestBridge.GetWhipAudioClip(template, out var startTime);
        var emergeClip = VoidCrestBridge.GetWhipEmergeAudioClip(template);

        VoidCrestBridge.StripUnsafeComponents(clone);

        clone.transform.localPosition = template.transform.localPosition;
        clone.transform.localRotation = template.transform.localRotation;
        clone.transform.localScale = ApplyNeedleScale(template.transform.localScale, longclaw, vertical);

        // Ensure sprite renderer matches sorting order of remote player
        MatchPlayerSorting(playerObject, clone, orderOffset: 2);

        clone.SetActive(true);

        var animator = clone.GetComponent<Animator>();
        if (animator != null) {
            animator.speed = animatorSpeed;
            animator.Play(0, 0, 0f);
        }

        PlayAudioAt(emergeClip, playerObject.transform.position, 0.32f);
        PlayAudioWithOffset(whipClip, playerObject.transform.position, 0.85f, startTime);

        clone.DestroyAfterTime(lifetime);
    }

    private static void PlayAbyssBall(
        GameObject playerObject,
        GameObject localVoidRoot,
        string attackName,
        float startNormalizedTime,
        float animatorSpeed,
        float lifetime,
        bool longclaw,
        bool vertical
    ) {
        var template = localVoidRoot.FindGameObjectInChildren(attackName);
        if (template == null) {
            return;
        }

        var attacksParent = GetOrCreateChild(playerObject, "Attacks");
        var clone = Object.Instantiate(template, attacksParent.transform);
        clone.name = $"Remote Void {attackName}";

        VoidCrestBridge.StripUnsafeComponents(clone);

        clone.transform.localPosition = template.transform.localPosition;
        clone.transform.localRotation = template.transform.localRotation;
        clone.transform.localScale = ApplyNeedleScale(template.transform.localScale, longclaw, vertical);

        MatchPlayerSorting(playerObject, clone, orderOffset: 2);
        clone.SetActive(true);

        var animator = clone.GetComponent<Animator>();
        if (animator != null) {
            animator.speed = animatorSpeed;
            animator.Play("Abyss Ball", 0, startNormalizedTime);
        }

        clone.DestroyAfterTime(lifetime);
    }

    private static void PlayWallTendrils(GameObject playerObject, GameObject localVoidRoot, bool longclaw) {
        var template = localVoidRoot.FindGameObjectInChildren("WhipWallAttack");
        if (template == null) {
            return;
        }

        var attacksParent = GetOrCreateChild(playerObject, "Attacks");
        var clone = Object.Instantiate(template, attacksParent.transform);
        clone.name = "Remote Void Wall";

        VoidCrestBridge.StripUnsafeComponents(clone);

        clone.transform.localPosition = template.transform.localPosition;
        clone.transform.localRotation = template.transform.localRotation;
        clone.transform.localScale = ApplyNeedleScale(template.transform.localScale, longclaw, vertical: false);

        MatchPlayerSorting(playerObject, clone, orderOffset: 1);
        clone.SetActive(true);

        foreach (var anim in clone.GetComponentsInChildren<Animator>(true)) {
            anim.Play(0, 0, 0f);
        }

        foreach (var ps in clone.GetComponentsInChildren<ParticleSystem>(true)) {
            ps.Play(true);
        }

        clone.DestroyAfterTime(0.75f);
    }

    private static void PlayBlackWave(
        GameObject playerObject,
        bool longclaw,
        Action<GameObject>? configurePvpHitbox
    ) {
        var template = VoidCrestBridge.GetBlackWavePrefab();
        if (template == null) {
            return;
        }

        // In Silksong/SSMP, localScale.x < 0 faces right (+1) and localScale.x > 0 faces left (-1)
        var facingRight = playerObject.transform.localScale.x < 0f;
        var direction = facingRight ? 1f : -1f;

        var waveObj = Object.Instantiate(template, playerObject.transform.position, Quaternion.identity);
        waveObj.name = "Remote Void BlackWave";

        VoidCrestBridge.StripUnsafeComponents(waveObj, stripColliders: false);

        var scaleMult = longclaw ? Gameplay.LongNeedleMultiplier : Vector2.one;
        var baseScale = template.transform.localScale;
        waveObj.transform.localScale = new Vector3(
            Mathf.Abs(baseScale.x) * scaleMult.x * direction,
            Mathf.Abs(baseScale.y) * scaleMult.y,
            baseScale.z
        );

        MatchPlayerSorting(playerObject, waveObj, orderOffset: 2);

        // Disable all colliders except optional PvP hitbox on bullet
        foreach (var col in waveObj.GetComponentsInChildren<Collider2D>(true)) {
            col.enabled = false;
        }

        var bullet = waveObj.FindGameObjectInChildren("bullet");
        var blast = waveObj.FindGameObjectInChildren("blast");

        if (bullet != null && configurePvpHitbox != null) {
            var bulletBox = bullet.GetComponent<BoxCollider2D>();
            if (bulletBox != null) {
                bulletBox.isTrigger = true;
                bulletBox.size = new Vector2(1.18f, 1.08f);
                bulletBox.enabled = true;
                configurePvpHitbox(bullet);
            }
        }

        waveObj.SetActive(true);

        if (bullet != null) {
            var bulletAnim = bullet.GetComponent<Animator>();
            if (bulletAnim != null) {
                bulletAnim.Play("fire", 0, 0f);
            }
        }

        if (blast != null) {
            // Detach origin blast so it stays where the projectile was cast
            blast.transform.SetParent(null, true);
            var blastAnim = blast.GetComponent<Animator>();
            if (blastAnim != null) {
                blastAnim.Play("New State", 0, 0f);
            }

            blast.DestroyAfterTime(0.45f);
        }

        PlayAudioAt(VoidCrestBridge.GetBlackWaveAudioClip(), playerObject.transform.position, 0.85f);

        MonoBehaviourUtil.Instance.StartCoroutine(DriveBlackWaveRoutine(waveObj, bullet, direction));
    }

    private static IEnumerator DriveBlackWaveRoutine(GameObject waveObj, GameObject? bullet, float direction) {
        const float speed = 24f;
        const float maxRange = 34f;
        const float fadeDuration = 0.13f;

        var terrainMask = LayerMask.GetMask("Terrain");
        var travelled = 0f;
        var bulletSprite = bullet != null ? bullet.GetComponent<SpriteRenderer>() : null;

        while (waveObj != null && travelled < maxRange) {
            var step = speed * Time.deltaTime;
            var pos = (Vector2) waveObj.transform.position;
            var hit = Physics2D.Raycast(pos, new Vector2(direction, 0f), step + 0.6f, terrainMask);
            if (hit.collider != null) {
                waveObj.transform.position = new Vector3(hit.point.x, pos.y, waveObj.transform.position.z);
                break;
            }

            waveObj.transform.position = new Vector3(pos.x + direction * step, pos.y, waveObj.transform.position.z);
            travelled += step;
            yield return null;
        }

        if (waveObj == null) {
            yield break;
        }

        // Disable PvP hitbox once fading starts
        foreach (var col in waveObj.GetComponentsInChildren<Collider2D>(true)) {
            col.enabled = false;
        }

        var fade = 0f;
        while (waveObj != null && fade < fadeDuration) {
            fade += Time.deltaTime;
            if (bulletSprite != null) {
                var a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fade / fadeDuration));
                bulletSprite.color = new Color(1f, 1f, 1f, a);
            }

            yield return null;
        }

        if (waveObj != null) {
            Object.Destroy(waveObj);
        }
    }

    private static void PlayAbyssShriek(
        GameObject playerObject,
        GameObject localVoidRoot,
        bool longclaw,
        Action<GameObject>? configurePvpHitbox
    ) {
        var screamRoot = localVoidRoot.FindGameObjectInChildren("Abyss Shriek");
        var visualTemplate = screamRoot?.FindGameObjectInChildren("Void Scream");
        if (visualTemplate == null) {
            return;
        }

        var attacksParent = GetOrCreateChild(playerObject, "Attacks");
        var clone = Object.Instantiate(visualTemplate, attacksParent.transform);
        clone.name = "Remote Void Abyss Shriek";

        VoidCrestBridge.StripUnsafeComponents(clone);

        clone.transform.localPosition = visualTemplate.transform.localPosition;
        clone.transform.localRotation = Quaternion.identity;
        clone.transform.localScale = ApplyNeedleScale(visualTemplate.transform.localScale, longclaw, vertical: true);

        MatchPlayerSorting(playerObject, clone, orderOffset: 2);

        if (configurePvpHitbox != null) {
            var box = clone.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = new Vector2(3.6f, 4.2f);
            box.offset = new Vector2(0f, 1.8f);
            configurePvpHitbox(clone);
        }

        clone.SetActive(true);

        foreach (var anim in clone.GetComponentsInChildren<Animator>(true)) {
            anim.speed = 1f;
            anim.Play("New State", 0, 0f);
        }

        PlayAudioAt(VoidCrestBridge.GetAbyssShriekAudioClip(), playerObject.transform.position, 0.9f);

        clone.DestroyAfterTime(0.65f);
    }

    private static void PlayVoidCharge(GameObject playerObject) {
        if (!VoidCrestBridge.TryGetVoidChargeAssets(out var frames, out var dashAudio, out _)) {
            return;
        }

        if (frames == null || frames.Length == 0) {
            return;
        }

        PlayAudioAt(dashAudio, playerObject.transform.position, 0.62f);

        var attacksParent = GetOrCreateChild(playerObject, "Attacks");
        var wakeObj = new GameObject("Remote Void Charge Wake");
        wakeObj.transform.SetParent(attacksParent.transform, false);
        wakeObj.transform.localPosition = new Vector3(3.03f, -0.12f, 0.01f);
        wakeObj.transform.localScale = new Vector3(-0.84f, 0.84f, 1f);

        var sr = wakeObj.AddComponent<SpriteRenderer>();
        sr.sprite = frames[0];
        sr.color = new Color(1f, 1f, 1f, 0.88f);
        MatchPlayerSorting(playerObject, wakeObj, orderOffset: 0);

        MonoBehaviourUtil.Instance.StartCoroutine(AnimateVoidChargeRoutine(wakeObj, sr, frames));
    }

    private static IEnumerator AnimateVoidChargeRoutine(GameObject wakeObj, SpriteRenderer sr, Sprite[] frames) {
        const float duration = 0.42f;
        var elapsed = 0f;

        while (wakeObj != null && elapsed < duration) {
            elapsed += Time.deltaTime;
            var step = (int) (elapsed * 25f);
            var idx = step == 0 || frames.Length <= 1
                ? 0
                : 1 + (step - 1) % (frames.Length - 1);
            sr.sprite = frames[Mathf.Clamp(idx, 0, frames.Length - 1)];

            if (elapsed > duration - 0.1f) {
                var a = Mathf.Clamp01((duration - elapsed) / 0.1f) * 0.88f;
                sr.color = new Color(1f, 1f, 1f, a);
            }

            yield return null;
        }

        if (wakeObj != null) {
            Object.Destroy(wakeObj);
        }
    }

    private static void StartDiveTrail(GameObject playerObject, GameObject effectsParent, Sprite[]? blastSprites) {
        StopDiveTrail(effectsParent);

        var trailObj = new GameObject(DiveTrailObjectName);
        trailObj.transform.SetParent(effectsParent.transform, false);
        trailObj.transform.localPosition = new Vector3(0f, 0.35f, 0.01f);
        trailObj.transform.localScale = new Vector3(1.1f, 1.5f, 1f);

        var localBindEffects = VoidCrestBridge.GetLocalBindEffectsRoot();
        var localPtVoid = localBindEffects?.FindGameObjectInChildren(VoidParticlesName);
        if (localPtVoid != null) {
            var psObj = Object.Instantiate(localPtVoid, trailObj.transform);
            VoidCrestBridge.StripUnsafeComponents(psObj);
            psObj.transform.localPosition = Vector3.zero;
            psObj.SetActive(true);
            var ps = psObj.GetComponent<ParticleSystem>();
            if (ps != null) {
                var em = ps.emission;
                em.rateOverTime = 45f;
                ps.Play(true);
            }
        }

        if (blastSprites != null && blastSprites.Length > 0) {
            var sr = trailObj.AddComponent<SpriteRenderer>();
            sr.sprite = blastSprites[0];
            sr.color = new Color(0.02f, 0.02f, 0.02f, 0.72f);
            MatchPlayerSorting(playerObject, trailObj, orderOffset: -1);
        }

        trailObj.DestroyAfterTime(1.5f);
    }

    private static void StopDiveTrail(GameObject effectsParent) {
        var existing = effectsParent.FindGameObjectInChildren(DiveTrailObjectName);
        if (existing != null) {
            Object.Destroy(existing);
        }
    }

    private static void SpawnDragoonBlast(
        GameObject playerObject,
        RuntimeAnimatorController? dragoonController,
        Sprite[]? blastSprites
    ) {
        var pos = playerObject.transform.position;
        var terrainMask = LayerMask.GetMask("Terrain");
        var floorHit = Physics2D.Raycast(pos, Vector2.down, 4f, terrainMask);
        var blastPos = floorHit.collider != null
            ? new Vector3(pos.x, floorHit.point.y, pos.z - 0.01f)
            : new Vector3(pos.x, pos.y - 0.9f, pos.z - 0.01f);

        var blastRoot = new GameObject("Remote Void Dragoon Blast");
        blastRoot.transform.position = blastPos;

        if (dragoonController != null) {
            var animObj = new GameObject("dragoon_blast_anim");
            animObj.transform.SetParent(blastRoot.transform, false);
            animObj.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            animObj.transform.localScale = new Vector3(1.15f, 1.15f, 1f);

            var sr = animObj.AddComponent<SpriteRenderer>();
            sr.color = new Color(0.03f, 0.03f, 0.03f, 0.95f);
            if (blastSprites != null && blastSprites.Length > 0) {
                sr.sprite = blastSprites[0];
            }

            MatchPlayerSorting(playerObject, animObj, orderOffset: 2);

            var anim = animObj.AddComponent<Animator>();
            anim.runtimeAnimatorController = dragoonController;
            anim.Play("Phantom_Dragoon_Blast", 0, 0f);
        }

        SpawnVoidFramesBurst(blastPos + Vector3.up * 0.6f, "sweep", 1.8f, 0.35f);
        blastRoot.DestroyAfterTime(0.85f);
    }

    private static void PlayVoidSurge(GameObject playerObject) {
        var wavePrefab = VoidCrestBridge.GetVoidSurgeWavePrefab();
        var facingRight = playerObject.transform.localScale.x < 0f;
        var direction = facingRight ? 1f : -1f;

        PlayAudioAt(VoidCrestBridge.GetVoidSurgeAudioClip(), playerObject.transform.position, 0.85f);

        if (wavePrefab == null) {
            // Fallback burst if AreaAbyss wave prefab hasn't been loaded yet
            SpawnVoidFramesBurst(playerObject.transform.position + new Vector3(direction * 1.5f, 0f, 0f), "sweep", 1.8f, 0.45f);
            return;
        }

        var pos = playerObject.transform.position;
        var terrainMask = LayerMask.GetMask("Terrain");
        var floorHit = Physics2D.Raycast(pos, Vector2.down, 4f, terrainMask);
        var spawnY = floorHit.collider != null ? floorHit.point.y : pos.y - 0.9f;

        var waveObj = Object.Instantiate(wavePrefab, new Vector3(pos.x, spawnY, pos.z - 0.01f), Quaternion.identity);
        waveObj.name = "Remote Void Surge Wave";
        VoidCrestBridge.StripUnsafeComponents(waveObj);

        waveObj.transform.localScale = new Vector3(direction * 0.85f, 0.85f, 1f);
        MatchPlayerSorting(playerObject, waveObj, orderOffset: 1);
        waveObj.SetActive(true);

        foreach (var anim in waveObj.GetComponentsInChildren<Animator>(true)) {
            anim.Play(0, 0, 0f);
        }

        foreach (var ps in waveObj.GetComponentsInChildren<ParticleSystem>(true)) {
            ps.Play(true);
        }

        MonoBehaviourUtil.Instance.StartCoroutine(DriveVoidSurgeRoutine(waveObj, direction));
    }

    private static IEnumerator DriveVoidSurgeRoutine(GameObject waveObj, float direction) {
        const float travelSpeed = 14f;
        const float travelTime = 0.65f;
        var elapsed = 0f;
        var terrainMask = LayerMask.GetMask("Terrain");

        while (waveObj != null && elapsed < travelTime) {
            var dt = Time.deltaTime;
            elapsed += dt;
            var pos = waveObj.transform.position;
            var hit = Physics2D.Raycast(new Vector2(pos.x, pos.y + 0.6f), new Vector2(direction, 0f), travelSpeed * dt + 0.6f, terrainMask);
            if (hit.collider == null) {
                waveObj.transform.position = new Vector3(pos.x + direction * travelSpeed * dt, pos.y, pos.z);
            }

            yield return null;
        }

        yield return new WaitForSeconds(0.45f);

        if (waveObj != null) {
            Object.Destroy(waveObj);
        }
    }

    private static void PlayVoidCoil(GameObject playerObject) {
        VoidCrestBridge.GetVoidCoilAudio(out var wind, out var lash, out var burst);
        var pos = playerObject.transform.position;

        PlayAudioAt(wind, pos, 0.8f);
        SpawnVoidFramesBurst(pos, "coil", 1.75f, 0.42f);

        AnimationUtil.ExecuteActionAfterDelay(() => {
            if (playerObject == null) {
                return;
            }

            PlayAudioAt(lash, playerObject.transform.position, 0.85f);
            SpawnVoidFramesBurst(playerObject.transform.position, "clutch", 2.0f, 0.35f);
        }, 0.14f);

        AnimationUtil.ExecuteActionAfterDelay(() => {
            if (playerObject == null) {
                return;
            }

            PlayAudioAt(burst, playerObject.transform.position, 0.85f);
        }, 0.32f);
    }

    private static IEnumerator PlayBindArmsRoutine(GameObject playerObject, GameObject bindEffects, Sprite[] frames) {
        var armsObj = bindEffects.FindGameObjectInChildren(VoidBindArmsObjectName);
        SpriteRenderer sr;
        if (armsObj == null) {
            armsObj = new GameObject(VoidBindArmsObjectName);
            armsObj.transform.SetParent(bindEffects.transform, false);
            armsObj.transform.localPosition = new Vector3(0f, 0.08f, -0.02f);
            sr = armsObj.AddComponent<SpriteRenderer>();
        } else {
            sr = armsObj.GetComponent<SpriteRenderer>() ?? armsObj.AddComponent<SpriteRenderer>();
        }

        MatchPlayerSorting(playerObject, armsObj, orderOffset: 3);
        armsObj.SetActive(true);

        const float fps = 24f;
        var elapsed = 0f;
        var duration = frames.Length / fps;

        while (armsObj != null && armsObj.activeSelf && elapsed < duration) {
            var idx = Mathf.Clamp((int) (elapsed * fps), 0, frames.Length - 1);
            sr.sprite = frames[idx];
            sr.color = Color.white;
            elapsed += Time.deltaTime;
            yield return null;
        }

        if (armsObj != null) {
            armsObj.SetActive(false);
        }
    }

    private static void SpawnVoidFramesBurst(Vector3 worldPos, string kind, float scale, float duration) {
        var strip = VoidCrestBridge.GetVoidFramesStrip(kind);
        if (strip == null || strip.Length == 0) {
            return;
        }

        var obj = new GameObject($"Remote VoidFrames ({kind})");
        obj.transform.position = new Vector3(worldPos.x, worldPos.y, worldPos.z - 0.02f);
        obj.transform.localScale = new Vector3(scale, scale, 1f);

        var sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = strip[0];
        sr.color = Color.white;

        var hero = HeroController.SilentInstance;
        if (hero != null && hero.TryGetComponent<Renderer>(out var heroRenderer)) {
            sr.sortingLayerID = heroRenderer.sortingLayerID;
            sr.sortingOrder = heroRenderer.sortingOrder + 2;
        }

        MonoBehaviourUtil.Instance.StartCoroutine(AnimateSpriteStripRoutine(obj, sr, strip, duration));
    }

    private static IEnumerator AnimateSpriteStripRoutine(GameObject obj, SpriteRenderer sr, Sprite[] strip, float duration) {
        var age = 0f;
        while (obj != null && age < duration) {
            var idx = Mathf.Clamp((int) (age / duration * strip.Length), 0, strip.Length - 1);
            sr.sprite = strip[idx];
            age += Time.deltaTime;
            yield return null;
        }

        if (obj != null) {
            Object.Destroy(obj);
        }
    }

    #endregion

    #region Helpers

    private static GameObject GetOrCreateChild(GameObject parent, string name) {
        var child = parent.FindGameObjectInChildren(name);
        if (child == null) {
            child = new GameObject(name);
            child.transform.SetParent(parent.transform, false);
        }

        return child;
    }

    private static GameObject? GetOrCloneChild(GameObject targetParent, GameObject sourceParent, string childName) {
        var existing = targetParent.FindGameObjectInChildren(childName);
        if (existing != null) {
            return existing;
        }

        var localObj = sourceParent.FindGameObjectInChildren(childName);
        if (localObj == null) {
            return null;
        }

        var clone = Object.Instantiate(localObj, targetParent.transform);
        clone.name = childName;
        VoidCrestBridge.StripUnsafeComponents(clone);
        return clone;
    }

    private static Vector3 ApplyNeedleScale(Vector3 baseScale, bool longclaw, bool vertical) {
        if (!longclaw) {
            return baseScale;
        }

        var mult = Gameplay.LongNeedleMultiplier;
        if (vertical) {
            mult = new Vector2(mult.y, mult.x);
        }

        return new Vector3(baseScale.x * mult.x, baseScale.y * mult.y, baseScale.z);
    }

    private static void MatchPlayerSorting(GameObject playerObject, GameObject targetObj, int orderOffset) {
        if (!playerObject.TryGetComponent<Renderer>(out var playerRenderer)) {
            return;
        }

        foreach (var r in targetObj.GetComponentsInChildren<Renderer>(true)) {
            r.sortingLayerID = playerRenderer.sortingLayerID;
            r.sortingOrder = playerRenderer.sortingOrder + orderOffset;
        }
    }

    private static void PlayAudioAt(AudioClip? clip, Vector3 position, float volume) {
        if (clip == null) {
            return;
        }

        var audioEvent = new AudioEvent {
            Clip = clip,
            PitchMin = 0.96f,
            PitchMax = 1.04f,
            Volume = volume
        };
        audioEvent.SpawnAndPlayOneShot(position);
    }

    private static void PlayAudioWithOffset(AudioClip? clip, Vector3 position, float volume, float startTime) {
        if (clip == null) {
            return;
        }

        if (startTime <= 0.001f || startTime >= clip.length) {
            PlayAudioAt(clip, position, volume);
            return;
        }

        try {
            var prefab = Audio.DefaultAudioSourcePrefab;
            if (prefab == null) {
                PlayAudioAt(clip, position, volume);
                return;
            }

            var source = prefab.Spawn(position);
            source.clip = clip;
            source.volume = volume;
            source.pitch = UnityEngine.Random.Range(0.96f, 1.04f);
            source.time = startTime;
            source.Play();
        } catch (Exception e) {
            Logger.Debug($"PlayAudioWithOffset fallback: {e.Message}");
            PlayAudioAt(clip, position, volume);
        }
    }

    #endregion

    /// <summary>
    /// Phase of the VoidCrestV1 Descending Void dive attack.
    /// </summary>
    public enum VoidDivePhase {
        Gather,
        Dive,
        Impact
    }

    /// <summary>
    /// Tracks original colors of renderers on pooled remote Silk Skill objects so Void ink tinting
    /// can be cleanly reversed whenever a player switches away from VoidCrestV1.
    /// </summary>
    private sealed class VoidSilkTintState : MonoBehaviour {
        private readonly Dictionary<SpriteRenderer, Color> _originalSprites = [];
        private readonly Dictionary<tk2dBaseSprite, Color> _originalTk2d = [];
        private readonly Dictionary<ParticleSystem, ParticleSystem.MinMaxGradient> _originalParticles = [];
        private bool _tinted;

        public void ApplyVoidInk() {
            foreach (var sr in GetComponentsInChildren<SpriteRenderer>(true)) {
                if (sr == null) {
                    continue;
                }

                if (!_originalSprites.ContainsKey(sr)) {
                    _originalSprites[sr] = sr.color;
                }

                var orig = _originalSprites[sr];
                sr.color = new Color(VoidInkColor.r, VoidInkColor.g, VoidInkColor.b, orig.a);
            }

            foreach (var tk in GetComponentsInChildren<tk2dBaseSprite>(true)) {
                if (tk == null) {
                    continue;
                }

                if (!_originalTk2d.ContainsKey(tk)) {
                    _originalTk2d[tk] = tk.color;
                }

                var orig = _originalTk2d[tk];
                tk.color = new Color(VoidInkColor.r, VoidInkColor.g, VoidInkColor.b, orig.a);
            }

            foreach (var ps in GetComponentsInChildren<ParticleSystem>(true)) {
                if (ps == null) {
                    continue;
                }

                var main = ps.main;
                if (!_originalParticles.ContainsKey(ps)) {
                    _originalParticles[ps] = main.startColor;
                }

                main.startColor = new ParticleSystem.MinMaxGradient(VoidInkColor);
            }

            _tinted = true;
        }

        public void Restore() {
            if (!_tinted) {
                return;
            }

            foreach (var kv in _originalSprites) {
                if (kv.Key != null) {
                    kv.Key.color = kv.Value;
                }
            }

            foreach (var kv in _originalTk2d) {
                if (kv.Key != null) {
                    kv.Key.color = kv.Value;
                }
            }

            foreach (var kv in _originalParticles) {
                if (kv.Key != null) {
                    var main = kv.Key.main;
                    main.startColor = kv.Value;
                }
            }

            _tinted = false;
        }
    }
}

/// <summary>
/// Animation effect adapter for VoidCrestV1 Descending Void dive phases (Gather / Dive / Impact).
/// </summary>
internal sealed class VoidDiveEffect : AnimationEffect {
    private readonly VoidCrestEffects.VoidDivePhase _phase;

    public VoidDiveEffect(VoidCrestEffects.VoidDivePhase phase) {
        _phase = phase;
    }

    /// <inheritdoc/>
    public override void Play(GameObject playerObject, CrestType crestType, byte[]? effectInfo) {
        VoidCrestEffects.PlayVoidDivePhase(playerObject, _phase);
    }

    /// <inheritdoc/>
    public override byte[]? GetEffectInfo() => null;
}

/// <summary>
/// Animation effect adapter for VoidCrest normal-form movement bursts (Void Pull / Vault / Spike).
/// </summary>
internal sealed class VoidMovementBurstEffect : AnimationEffect {
    private readonly bool _isVaultOrSpike;

    public VoidMovementBurstEffect(bool isVaultOrSpike) {
        _isVaultOrSpike = isVaultOrSpike;
    }

    /// <inheritdoc/>
    public override void Play(GameObject playerObject, CrestType crestType, byte[]? effectInfo) {
        VoidCrestEffects.PlayVoidMovementBurst(playerObject, _isVaultOrSpike);
    }

    /// <inheritdoc/>
    public override byte[]? GetEffectInfo() => null;
}
