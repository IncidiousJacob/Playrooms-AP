using HarmonyLib;
using TwoPixels.Enemy;
using UnityEngine;
using UnityEngine.AI;

namespace PlayroomsAP;

public static class SusanneTrap
{
    const float FollowDistance = 3.5f, SprintGrace = 0.4f, FinishTimeout = 15f, WarningWindow = 3f, WarnEvery = 1.5f;
    static float _warnUntil, _nextWarn;

    static SusanneHallMonitor _hm;
    static bool _active, _rushed, _ending, _caught;
    static float _endAt, _sprintFor, _savedUnseen, _savedCooldown;
    static bool _savedActive;
    static Vector3 _lastPlayer;
    static Transform _savedParent, _savedLookTarget;
    static Vector2 _savedTwitch;
    static float _savedJerk;
    static int _savedGlitch;
    static float _speed, _lastSprintTime;

    public static bool Active => _active;

    public static void Reset()
    {
        if (_active) End("reset");
        _hm = null;
    }

    public static void Start()
    {
        if (_active) { _endAt = Mathf.Max(_endAt, Time.time + 20f); GameBridge.Notify("Susanne is still watching you..."); return; }
        _hm = null;
        foreach (var h in GameBridge.FindAll<SusanneHallMonitor>()) { _hm = h; break; }
        var cam = Camera.main;
        if (_hm == null || cam == null)
        {
            Plugin.Logger.LogWarning("Susanne Trap: Susanne isn't loaded");
            GameBridge.Notify("Susanne Trap: you feel watched... but she's nowhere to be found.");
            return;
        }
        if (!_hm.gameObject.activeInHierarchy)
        {
            for (var t = _hm.transform; t != null; t = t.parent) if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            Plugin.Logger.LogInfo("Susanne Trap: her object was inactive, activated it");
        }
        if (!_hm.enabled) _hm.enabled = true;
        try { if (_hm._move == null || _hm._sprint == null) Plugin.Logger.LogInfo($"Susanne Trap: hooking her services ({_hm.HookServices()})"); }
        catch (System.Exception e) { Plugin.Logger.LogWarning("Susanne Trap hook: " + e.Message); }
        try
        {
            _savedTwitch = _hm.headTwitch;
            _savedJerk = _hm.bodyJerk;
            _savedGlitch = _hm.glitchEvery;
            _hm.headTwitch = new Vector2(9999f, 9999f);
            _hm.bodyJerk = 0f;
            _hm.glitchEvery = 0;
            var la = _hm.lookAt;
            if (la != null) { _savedLookTarget = la.Target; la.Target = cam.transform; }
        }
        catch (System.Exception e) { Plugin.Logger.LogWarning("Susanne Trap calm: " + e.Message); }
        _savedParent = _hm.transform.parent;
        _hm.transform.SetParent(null, true);
        _savedActive = _hm._active;
        _savedUnseen = _hm.unseenToHide;
        _savedCooldown = _hm.reappearCooldown;
        _hm._active = true;
        _hm.unseenToHide = 9999f;
        _hm.reappearCooldown = 0f;
        _active = true;
        _rushed = false;
        _caught = false;
        _placed = false;
        _anim = null;
        _sprintFor = 0f;
        _endAt = Time.time + Random.Range(20f, 30f);
        _warnUntil = Time.time + WarningWindow;
        _nextWarn = 0f;
        _lastPlayer = cam.transform.position;
        Place(cam.transform);
        Show();
        _hm._phase = SusanneHallMonitor.Phase.Warning;
        Status("start");
        Plugin.Logger.LogInfo($"Susanne Trap: following for {_endAt - Time.time:0} s{(GameBridge.IsCozy ? " (cozy, harmless)" : "")}");
        GameBridge.Notify(GameBridge.IsCozy ? "Susanne is following you..." : "Susanne is following you... don't run.");
    }

    const float WalkSpeed = 3.2f, RushSpeed = 7.5f, CatchReach = 1.3f, TeleportBeyond = 18f;

    static void Place(Transform view)
    {
        var fwd = view.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        fwd.Normalize();
        var feet = view.position - new Vector3(0f, 1.6f, 0f);
        var want = feet - fwd * FollowDistance;
        if (NavMesh.SamplePosition(want, out var hit, 3f, NavMesh.AllAreas)) want = hit.position;
        _hm.transform.position = want;
        Face(feet);
    }

    static void Face(Vector3 feet)
    {
        var t = _hm.transform;
        var look = feet - t.position; look.y = 0f;
        if (look.sqrMagnitude > 0.01f)
            t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(look.normalized, Vector3.up), 360f * Time.deltaTime);
    }

    static float Step(Transform view, float speed, float stopAt)
    {
        var feet = view.position - new Vector3(0f, 1.6f, 0f);
        var t = _hm.transform;
        var to = feet - t.position; to.y = 0f;
        float dist = to.magnitude;
        if (dist > TeleportBeyond) { Place(view); return FollowDistance; }
        if (dist > stopAt)
        {
            var next = t.position + to / dist * Mathf.Min(speed * Time.deltaTime, dist - stopAt);
            if (NavMesh.SamplePosition(next, out var hit, 1.5f, NavMesh.AllAreas)) next = hit.position;
            t.position = next;
        }
        Face(feet);
        return dist;
    }

    static float _nextStatus;

    static string Look()
    {
        try
        {
            var cam = Camera.main;
            var rs = _hm._renderers;
            if (rs == null || rs.Length == 0 || cam == null) return "";
            var r = rs[0];
            int layer = r.gameObject.layer;
            var mat = r.sharedMaterial;
            return $", layer {layer} ({LayerMask.LayerToName(layer)}) {( (cam.cullingMask & (1 << layer)) != 0 ? "seen by camera" : "NOT in camera mask")}, " +
                   $"rendering layers {r.renderingLayerMask}, isVisible {r.isVisible}, material {(mat != null ? mat.name + "/" + mat.shader.name : "none")}";
        }
        catch (System.Exception e) { return ", look error " + e.Message; }
    }

    static void Show()
    {
        _hm.SetVisible(true);
        try
        {
            var rs = _hm._renderers;
            if (rs != null)
                foreach (var r in rs)
                {
                    if (r == null) continue;
                    if (!r.enabled) r.enabled = true;
                    if (r.forceRenderingOff) r.forceRenderingOff = false;
                }
        }
        catch { }
    }

    static void Status(string when)
    {
        try
        {
            var cam = Camera.main;
            int on = 0, all = 0;
            var rs = _hm._renderers;
            if (rs != null) foreach (var r in rs) { if (r == null) continue; all++; if (r.enabled && r.gameObject.activeInHierarchy) on++; }
            string where = "";
            if (rs != null)
                foreach (var r in rs)
                    if (r != null) { where = $", model at {r.bounds.center} (renderer {r.name}, {(r.transform.IsChildOf(_hm.transform) ? "child" : "separate")}, root {r.transform.root.name})"; break; }
            try
            {
                var anim = _hm.animator;
                if (anim != null) where += $", animator {anim.name} at {anim.transform.position}{(anim.transform.IsChildOf(_hm.transform) ? " (child)" : " (separate)")}";
            }
            catch { }
            Plugin.Logger.LogInfo($"Susanne Trap [{when}]: phase {_hm._phase}, active {_hm._active}, object {_hm.gameObject.activeInHierarchy}, " +
                                  $"enabled {_hm.enabled}, renderers {on}/{all}, at {_hm.transform.position}, " +
                                  $"{(cam != null ? Vector3.Distance(cam.transform.position, _hm.transform.position).ToString("0.0") + " m from you" : "")}, speed {_speed:0.0} m/s, her sprint timer {_hm._sprintTime:0.00}, granted {_granted}, sprint state {(_moveKnown ? (_behaviour ? "sprinting" : "not sprinting") : "missing")}{where}{Look()}");
        }
        catch (System.Exception e) { Plugin.Logger.LogWarning("Susanne Trap status: " + e.Message); }
    }

    static void AfterHer()
    {
        if (!_active || _hm == null) return;
        var phase = _hm._phase;
        if (_caught) return;
        var cam = Camera.main;
        if (cam == null) return;
        var before = _hm.transform.position;
        if (_rushed)
        {
            if (_caught) return;
            _hm._phase = SusanneHallMonitor.Phase.Rushing;
            float d = Step(cam.transform, RushSpeed, 0.6f);
            Animate((_hm.transform.position - before).magnitude, RushSpeed);
            _pos = _hm.transform.position; _rot = _hm.transform.rotation; _placed = true;
            if (d <= CatchReach)
            {
                _caught = true;
                Plugin.Logger.LogInfo("Susanne Trap: she caught you");
                _hm.Catch();
            }
            Show();
            return;
        }
        float followSpeed = WalkSpeed;
        if (GameBridge.IsCozy)
        {
            var feet = cam.transform.position; feet.y = _hm.transform.position.y;
            float gap = Vector3.Distance(feet, _hm.transform.position) - FollowDistance;
            followSpeed = Mathf.Max(WalkSpeed, _speed * 1.1f + Mathf.Max(0f, gap) * 2f);
        }
        Step(cam.transform, followSpeed, FollowDistance);
        var movedBy = before - _hm.transform.position; movedBy.y = 0f;
        Animate(movedBy.magnitude, WalkSpeed);
        _pos = _hm.transform.position; _rot = _hm.transform.rotation; _placed = true;
        _hm._phase = SusanneHallMonitor.Phase.Warning;
        Show();
    }

    [HarmonyPatch(typeof(SusanneHallMonitor), nameof(SusanneHallMonitor.Update))]
    static class AfterUpdate { static void Postfix() { try { AfterHer(); } catch (System.Exception e) { Plugin.LogOnce("Susanne Trap update: " + e.Message); } } }

    [HarmonyPatch(typeof(SusanneHallMonitor), nameof(SusanneHallMonitor.OnAnimatorMove))]
    static class AfterRootMotion
    {
        static void Postfix()
        {
            try
            {
                if (!_active || _caught || _hm == null || !_placed) return;
                _hm.transform.SetPositionAndRotation(_pos, _rot);
            }
            catch { }
        }
    }

    static Vector3 _pos;
    static Quaternion _rot;
    static bool _placed;
    static string _anim;
    static float _nextStep;

    static void Animate(float moved, float topSpeed)
    {
        try
        {
            var anim = _hm.animator;
            if (anim == null) return;
            float speed = Time.deltaTime > 0f ? moved / Time.deltaTime : 0f;
            bool walking = speed > 0.3f;
            string want = walking ? _hm.rushState : _hm.idleState;
            if (!string.IsNullOrEmpty(want) && want != _anim)
            {
                anim.CrossFadeInFixedTime(want, 0.25f);
                _anim = want;
            }
            if (!string.IsNullOrEmpty(_hm.rushSpeedParameter))
                anim.SetFloat(_hm.rushSpeedParameter, walking ? _hm.rushSpeed * Mathf.Clamp(speed / RushSpeed, 0.35f, 1f) : _hm.idleSpeed);
            if (walking && Time.time >= _nextStep)
            {
                var iv = _hm.stepInterval;
                float gap = Random.Range(Mathf.Min(iv.x, iv.y), Mathf.Max(iv.x, iv.y));
                if (gap <= 0f) gap = 0.5f;
                _nextStep = Time.time + gap * Mathf.Clamp(RushSpeed / Mathf.Max(speed, 0.5f), 1f, 2.5f) * 0.5f;
                _hm.PlayStep();
            }
        }
        catch (System.Exception e) { Plugin.LogOnce("Susanne Trap animation: " + e.Message); }
    }

    static bool _granted, _behaviour, _moveKnown;
    static TwoPixels.Player.SprintBehaviour _playerSprint;

    [HarmonyPatch(typeof(TwoPixels.Player.SprintBehaviour), nameof(TwoPixels.Player.SprintBehaviour.UpdateBehaviour))]
    static class CatchSprint { static void Postfix(TwoPixels.Player.SprintBehaviour __instance) { _playerSprint = __instance; } }

    static bool Sprinting()
    {
        bool hers = false;
        try
        {
            var t = _hm._sprintTime;
            hers = t > _lastSprintTime + 0.0001f;
            _lastSprintTime = t;
        }
        catch { }
        try
        {
            var sp = _hm._sprint ?? _playerSprint;
            _granted = sp != null && sp.IsSprintGranted();
            var ss = sp?.SprintBehaviourState;
            _behaviour = ss != null && ss.IsSprinting;
            _moveKnown = ss != null;
        }
        catch { }
        return hers || _behaviour;
    }

    public static void Tick()
    {
        if (!_active) return;
        if (_hm == null) { _active = false; return; }
        var cam = Camera.main;
        var phase = _hm._phase;
        bool rushing = _rushed || phase == SusanneHallMonitor.Phase.Rushing || phase == SusanneHallMonitor.Phase.Screaming;
        if (Time.time >= _endAt && (!rushing || Time.time >= _endAt + FinishTimeout)) { End("time up"); return; }
        if (cam != null && Time.deltaTime > 0f)
        {
            var d = cam.transform.position - _lastPlayer; d.y = 0f;
            _speed = Mathf.Lerp(_speed, d.magnitude / Time.deltaTime, 0.2f);
            _lastPlayer = cam.transform.position;
        }
        if (Time.unscaledTime >= _nextStatus) { _nextStatus = Time.unscaledTime + 3f; Status("tick"); }
        if (cam == null || rushing) return;

        bool sprinting = Sprinting();
        if (!GameBridge.IsCozy && Time.time < _warnUntil)
        {
            if (sprinting && Time.time >= _nextWarn)
            {
                _nextWarn = Time.time + WarnEvery;
                GameBridge.Notify("Susanne says stop running");
                Plugin.Logger.LogInfo("Susanne Trap: warned you to stop running");
            }
            _sprintFor = 0f;
            return;
        }
        if (sprinting) _sprintFor += Time.deltaTime; else _sprintFor = 0f;
        if (_sprintFor >= SprintGrace && !GameBridge.IsCozy && !_rushed)
        {
            _rushed = true;
            Plugin.Logger.LogInfo("Susanne Trap: you sprinted, she rushes");
            _hm.BeginRush();
        }
    }

    static void End(string why)
    {
        _ending = true;
        _active = false;
        try
        {
            if (_hm != null)
            {
                var phase = _hm._phase;
                if (phase != SusanneHallMonitor.Phase.Screaming) _hm.Hide(false);
                if (_savedParent != null) _hm.transform.SetParent(_savedParent, true);
                _hm.unseenToHide = _savedUnseen;
                try
                {
                    _hm.headTwitch = _savedTwitch;
                    _hm.bodyJerk = _savedJerk;
                    _hm.glitchEvery = _savedGlitch;
                    var la = _hm.lookAt;
                    if (la != null) la.Target = _savedLookTarget;
                }
                catch { }
                _hm.reappearCooldown = _savedCooldown;
                _hm._active = _savedActive;
            }
        }
        catch (System.Exception e) { Plugin.Logger.LogWarning("Susanne Trap end: " + e.Message); }
        _ending = false;
        if (_hm != null) Status("end");
        Plugin.Logger.LogInfo($"Susanne Trap: over ({why})");
        if (why == "time up") GameBridge.Notify("Susanne has gone.");
    }

    [HarmonyPatch(typeof(SusanneHallMonitor), nameof(SusanneHallMonitor.Catch))]
    static class CozyCatch
    {
        static bool Prefix(SusanneHallMonitor __instance)
        {
            if (!_active || !GameBridge.IsCozy) return true;
            Plugin.Logger.LogInfo("Susanne Trap: catch skipped in cozy mode");
            __instance._phase = SusanneHallMonitor.Phase.Warning;
            return false;
        }
    }

    [HarmonyPatch(typeof(SusanneHallMonitor), nameof(SusanneHallMonitor.Hide))]
    static class NoHide
    {
        static int _blocked;
        static bool Prefix(bool slam)
        {
            if (!_active || _ending || _caught) return true;
            if (_blocked++ % 50 == 0) Plugin.Logger.LogInfo($"Susanne Trap: kept her from hiding (slam {slam}, {_blocked}x)");
            return false;
        }
    }

    [HarmonyPatch(typeof(SusanneHallMonitor), nameof(SusanneHallMonitor.BeginRush))]
    static class CozyRush
    {
        static bool Prefix() => !(_active && GameBridge.IsCozy);
    }
}
