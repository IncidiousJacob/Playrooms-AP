using System.Collections.Generic;

namespace PlayroomsAP;

public static class Toasts
{
    public class Toast { public string Title, Body; public float Shown = -1; }

    public const float Duration = 6f, Fade = 1f;
    public const int MaxVisible = 5;

    static readonly object Lock = new();
    static readonly List<Toast> Pending = new();
    public static readonly List<Toast> Visible = new();

    public static void Add(string title, string body)
    {
        Plugin.Logger.LogMessage($"{title}: {body}");
        lock (Lock) { Pending.Add(new Toast { Title = title, Body = body }); if (Pending.Count > 50) Pending.RemoveAt(0); }
    }

    public static void Update(float now)
    {
        Visible.RemoveAll(t => now - t.Shown > Duration);
        lock (Lock)
        {
            while (Visible.Count < MaxVisible && Pending.Count > 0)
            {
                var t = Pending[0]; Pending.RemoveAt(0);
                t.Shown = now; Visible.Add(t);
            }
        }
    }
}
