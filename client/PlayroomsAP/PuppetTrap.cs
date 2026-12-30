using HarmonyLib;
using TwoPixels.EasterEgg;
using TwoPixels.Enemy;
using UnityEngine;
using UnityEngine.AI;

namespace PlayroomsAP;

public static class PuppetTrap
{
    const float MinDistance = 7f, MaxDistance = 13f, Grace = 2f, HuntRange = 60f;

    static GameObject _go;
    static WeepingPuppet _p;
    static bool _active, _logged;
    static float _endAt, _startedAt, _waitUntil = -1f, _nextTry;

    internal static bool InGrace => _active && Time.time < _startedAt + Grace;

    public static bool Active => _active;

    internal static bool IsTrapPuppet(WeepingPuppet w)
    {
        try { return _active && _p != null && w != null && w.Pointer == _p.Pointer; }
        catch { return false; }
    }

    public static void Reset()
    {
        _waitUntil = -1f;
        if (_active) End("reset", false);
    }

    public static void Start()
    {
        if (_active)
        {
            _endAt = Mathf.Max(_endAt, Time.time + 20f);
            GameBridge.Notify("The Weeping Puppet is still out there...");
            return;
        }
        var cam = Camera.main;
        PhoneRingDirector dir = null;
        foreach (var d in GameBridge.FindAll<PhoneRingDirector>()) { if (d != null && d.puppetPrefab != null) { dir = d; break; } }
        if (dir == null || cam == null)
        {
            Plugin.Logger.LogWarning("Weeping Puppet Trap: the phone's puppet isn't loaded");
            GameBridge.Notify("Weeping Puppet Trap: something weeps in the distance... but nothing comes.");
            return;
        }
        var feet = cam.transform.position - new Vector3(0f, 1.6f, 0f);
        if (!Spot(cam.transform, feet, out var pos))
        {
            if (_waitUntil < 0f)
            {
                _waitUntil = Time.time + 60f;
                Plugin.Logger.LogInfo($"Weeping Puppet Trap: no spot {MinDistance:0} m or more away, waiting for one");
            }
            else if (Time.time > _waitUntil)
            {
                _waitUntil = -1f;
                Plugin.Logger.LogInfo("Weeping Puppet Trap: found no spot for it in a minute, skipped");
            }
            _nextTry = Time.time + 0.5f;
            return;
        }
        _waitUntil = -1f;
        var look = feet - pos; look.y = 0f;
        var rot = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look.normalized, Vector3.up) : Quaternion.identity;
        try
        {
            _go = Object.Instantiate(dir.puppetPrefab, pos, rot);
            _go.SetActive(true);
            _p = _go.GetComponentInChildren<WeepingPuppet>(true);
        }
        catch (System.Exception e)
        {
            Plugin.Logger.LogWarning("Weeping Puppet Trap: spawning failed: " + e.Message);
            if (_go != null) Object.Destroy(_go);
            _go = null;
            return;
        }
        if (_p == null)
        {
            Plugin.Logger.LogWarning("Weeping Puppet Trap: the spawned prefab has no WeepingPuppet");
            Object.Destroy(_go);
            _go = null;
            return;
        }
        _active = true;
        _logged = false;
        _startedAt = Time.time;
        _endAt = Time.time + Grace + Random.Range(20f, 30f);
        var room = GameBridge.Rooms?.PlayerRoom;
        try { _p.ConfigureSpawned(room, HuntRange, false); }
        catch (System.Exception e) { Plugin.Logger.LogWarning("Weeping Puppet Trap: configure failed: " + e.Message); }
        try { _p.Activate(); }
        catch (System.Exception e) { Plugin.Logger.LogWarning("Weeping Puppet Trap: activate failed: " + e.Message); }
        Plugin.Logger.LogInfo($"Weeping Puppet Trap: spawned at ({pos.x:0.0}, {pos.y:0.0}, {pos.z:0.0}) {Vector3.Distance(pos, feet):0.0} m away in {(room != null ? room.RoomId : "no room")}, " +
                              $"for {_endAt - Time.time:0} s{(GameBridge.IsCozy ? " (cozy, harmless)" : "")}, hunting {Safe(() => _p.IsHunting)}");
        GameBridge.Notify(GameBridge.IsCozy ? "The Weeping Puppet is following you..." : "The Weeping Puppet is coming for you... don't look away.");
    }

    static bool Spot(Transform view, Vector3 feet, out Vector3 pos)
    {
        pos = default;
        var fwd = view.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
        fwd.Normalize();
        if (!NavMesh.SamplePosition(feet, out var here, 3f, NavMesh.AllAreas)) return false;
        foreach (bool clear in new[] { true, false })
            foreach (float angle in new[] { 0f, 25f, -25f, 50f, -50f, 90f, -90f, 135f, -135f, 180f })
            {
                var dir = Quaternion.Euler(0f, angle, 0f) * fwd;
                for (float dist = MinDistance + 0.5f; dist <= MaxDistance; dist += 1.5f)
                {
                    var want = feet + dir * dist;
                    if (clear && Physics.Linecast(feet + Vector3.up, want + Vector3.up, ~0, QueryTriggerInteraction.Ignore)) break;
                    if (!NavMesh.SamplePosition(want, out var hit, 1.5f, NavMesh.AllAreas)) continue;
                    if (Vector3.Distance(hit.position, feet) < MinDistance) continue;
                    var path = new NavMeshPath();
                    if (!NavMesh.CalculatePath(hit.position, here.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                    pos = hit.position;
                    return true;
                }
            }
        return false;
    }

    static bool Safe(System.Func<bool> f) { try { return f(); } catch { return false; } }

    public static void Tick()
    {
        if (!_active)
        {
            if (_waitUntil >= 0f && Time.time >= _nextTry) Start();
            return;
        }
        if (_go == null || _p == null) { _active = false; _go = null; _p = null; return; }
        if (!_logged && Time.time > _startedAt + 3f)
        {
            _logged = true;
            var cam = Camera.main;
            float dist = cam != null ? Vector3.Distance(cam.transform.position, _p.transform.position) : -1f;
            Plugin.Logger.LogInfo($"Weeping Puppet Trap: after 3 s hunting {Safe(() => _p.IsHunting)}, {dist:0.0} m away, visible {Safe(() => _p.gameObject.activeInHierarchy)}");
        }
        bool dying = false;
        try { var es = _p.GetEnemyService(); dying = es != null && es.IsDeathFlowActive; } catch { }
        if (dying) { _endAt = Mathf.Max(_endAt, Time.time + 1f); return; }
        if (Time.time >= _endAt) End("time's up", true);
    }

    static void End(string why, bool toast)
    {
        _active = false;
        try { if (_go != null) Object.Destroy(_go); } catch { }
        _go = null;
        _p = null;
        Plugin.Logger.LogInfo("Weeping Puppet Trap: ended (" + why + ")");
        if (toast) GameBridge.Notify("The Weeping Puppet is gone.");
    }
}

[HarmonyPatch(typeof(WeepingPuppet), nameof(WeepingPuppet.Catch))]
static class PuppetTrapCatchPatch
{
    static bool Prefix(WeepingPuppet __instance) => !(GameBridge.IsCozy && PuppetTrap.IsTrapPuppet(__instance));
}

[HarmonyPatch(typeof(WeepingPuppet), nameof(WeepingPuppet.IsInTerritory))]
static class PuppetTrapTerritoryPatch
{
    static void Postfix(WeepingPuppet __instance, ref bool __result)
    {
        if (PuppetTrap.IsTrapPuppet(__instance)) __result = true;
    }
}

[HarmonyPatch(typeof(WeepingPuppet), nameof(WeepingPuppet.Update))]
static class PuppetTrapGracePatch
{
    static bool Prefix(WeepingPuppet __instance) => !(PuppetTrap.InGrace && PuppetTrap.IsTrapPuppet(__instance));
}
