using System.Collections.Generic;
using TwoPixels.Ball;
using UnityEngine;

namespace PlayroomsAP;

public static class Avatars
{
    class Avatar
    {
        public GameObject Root, Head;
        public Vector3 Target;
        public float Yaw, Pitch, Heard;
    }

    static readonly int[] Colors = { 3, 1, 4, 2 };
    static readonly Dictionary<int, Avatar> _all = new();

    public static void Clear()
    {
        foreach (var a in _all.Values) if (a.Root != null) Object.Destroy(a.Root);
        _all.Clear();
    }

    public static void Remove(int player)
    {
        if (!_all.TryGetValue(player, out var a)) return;
        if (a.Root != null) Object.Destroy(a.Root);
        _all.Remove(player);
    }

    public static void Update(int player, Vector3 pos, float yaw, float pitch)
    {
        if (!_all.TryGetValue(player, out var a))
        {
            _all[player] = a = new Avatar();
            try { Build(a, player); }
            catch (System.Exception e) { Plugin.Logger.LogWarning("Multiplayer: couldn't build a player's avatar: " + e.Message); }
            if (a.Root != null) a.Root.transform.position = pos;
        }
        a.Target = pos;
        a.Yaw = yaw;
        a.Pitch = pitch;
        a.Heard = Time.unscaledTime;
    }

    static void Build(Avatar a, int player)
    {
        a.Root = new GameObject("PlayroomsAP_Player" + player);
        Object.DontDestroyOnLoad(a.Root);
        Material mat = null;
        try { foreach (var bs in GameBridge.FindAll<BallService>()) { if (bs != null) { mat = bs.GetColorMaterial(Colors[player % Colors.Length]); break; } } } catch { }
        Part(a.Root, PrimitiveType.Capsule, new Vector3(0f, 0.85f, 0f), new Vector3(0.55f, 0.75f, 0.55f), mat);
        a.Head = Part(a.Root, PrimitiveType.Sphere, new Vector3(0f, 1.6f, 0f), new Vector3(0.38f, 0.38f, 0.38f), mat);
        var nose = Part(a.Root, PrimitiveType.Cube, new Vector3(0f, 0f, 0.22f), new Vector3(0.12f, 0.12f, 0.2f), mat);
        nose.transform.SetParent(a.Head.transform, false);
        Plugin.Logger.LogInfo($"Multiplayer: built the avatar of player {player}{(mat == null ? " (no ball material found)" : "")}");
    }

    static GameObject Part(GameObject root, PrimitiveType type, Vector3 local, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(type);
        var col = go.GetComponent<Collider>();
        if (col != null) Object.Destroy(col);
        go.transform.SetParent(root.transform, false);
        go.transform.localPosition = local;
        go.transform.localScale = scale;
        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    public static IEnumerable<(int player, Vector3 pos)> Positions()
    {
        foreach (var kv in _all) if (Time.unscaledTime - kv.Value.Heard < 3f) yield return (kv.Key, kv.Value.Target);
    }

    public static void Tick()
    {
        float k = 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime);
        foreach (var a in _all.Values)
        {
            if (a.Root == null) continue;
            bool show = Time.unscaledTime - a.Heard < 3f;
            if (a.Root.activeSelf != show) a.Root.SetActive(show);
            var t = a.Root.transform;
            if ((t.position - a.Target).sqrMagnitude > 25f) t.position = a.Target;
            else t.position = Vector3.Lerp(t.position, a.Target, k);
            t.rotation = Quaternion.Slerp(t.rotation, Quaternion.Euler(0f, a.Yaw, 0f), k);
            if (a.Head != null) a.Head.transform.localRotation = Quaternion.Euler(a.Pitch, 0f, 0f);
        }
    }
}
