using TwoPixels.BackroomCleaner;
using UnityEngine;

namespace PlayroomsAP;

public static class ElfTrap
{
    const float Warning = 10f, Seconds = 35f;
    static SeasonalElf _elf;
    static float _spawnAt = -1f, _endAt;
    static bool _sent;
    static Vector3 _target;

    public static bool Is(SeasonalElf elf) => _elf is not null && elf != null && _elf.Pointer == elf.Pointer;

    public static void Reset()
    {
        _elf = null;
        _spawnAt = -1f;
    }

    public static void Start()
    {
        if (_elf != null || _spawnAt >= 0f)
        {
            GameBridge.Notify("The elf is still looking for you...");
            return;
        }
        if (SeasonalEventNight.Instance == null) { Nobody("there are no elves here"); return; }
        _spawnAt = Time.time + Warning;
        Plugin.Logger.LogInfo($"Elf Trap: an elf comes out in {Warning:0} s");
        GameBridge.Notify($"You hear giggling... an elf comes for you in {Warning:0} seconds. Hide or keep quiet!");
    }

    static void Nobody(string why)
    {
        Plugin.Logger.LogWarning("Elf Trap: " + why);
        GameBridge.Notify("Elf Trap: you hear giggling... but nobody comes.");
    }

    static void Spawn()
    {
        _spawnAt = -1f;
        var night = SeasonalEventNight.Instance;
        _elf = night != null ? night.SpawnExtraElf(GameBridge.IsCozy) : null;
        if (_elf == null) { _elf = null; Nobody("the game had no place for an elf"); return; }
        _endAt = Time.time + Seconds;
        _sent = false;
        var cam = Camera.main;
        _target = cam != null ? cam.transform.position - new Vector3(0f, 1.6f, 0f) : _elf.transform.position;
        Plugin.Logger.LogInfo($"Elf Trap: an elf comes out at {_elf.transform.position}, {Vector3.Distance(_target, _elf.transform.position):0} m away, cozy {GameBridge.IsCozy}");
    }

    public static void Tick()
    {
        if (_spawnAt >= 0f)
        {
            if (Time.time >= _spawnAt) Spawn();
            return;
        }
        if (_elf is null) return;
        if (_elf == null) { _elf = null; return; }
        if (_elf.IsCatching) return;
        if (Time.time >= _endAt && (!_elf.IsChasing || Time.time >= _endAt + 40f))
        {
            try
            {
                SeasonalEventNight.Instance?._elves?.Remove(_elf);
                Object.Destroy(_elf.gameObject);
            }
            catch (System.Exception e) { Plugin.Logger.LogWarning("Elf Trap end: " + e.Message); }
            _elf = null;
            Plugin.Logger.LogInfo("Elf Trap: over");
            GameBridge.Notify("The elf has gone.");
            return;
        }
        if (_sent || _elf._mode == SeasonalElf.Mode.Emerge) return;
        if (_elf.IsChasing) { _sent = true; return; }
        if (_elf._agent == null || !_elf._agent.isOnNavMesh) return;
        _sent = true;
        _elf._target = _target;
        _elf.Enter(SeasonalElf.Mode.Investigate);
    }
}
