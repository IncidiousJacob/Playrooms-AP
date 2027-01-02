using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace PlayroomsAP;

public static class LetterLock
{
    public const string Kind = "letter";
    const int All = (1 << 26) - 1;

    static bool _on, _logged;
    static int _open = All;
    static float _next;
    static readonly Dictionary<IntPtr, bool> _typed = new();
    static sbyte[] _base;

    public static bool InSeed => _on;
    public static bool Hiding => _open != All;

    public static void Configure(bool on)
    {
        _on = on;
        if (on) Plugin.Logger.LogInfo("Randomize Letters: on");
    }

    static bool Has(int i) => SaveState.Current.Get(SaveState.Current.Received, Kind + ":" + (char)('a' + i)) > 0;

    public static void Received(string letter) => GameBridge.Notify($"Letter {letter.ToUpperInvariant()} is back!");

    public static string Summary()
    {
        var got = Enumerable.Range(0, 26).Where(Has).Select(i => (char)('A' + i)).ToList();
        return $"Letters: {got.Count} / 26" + (got.Count > 0 && got.Count < 26 ? $" ({new string(got.ToArray())})" : "");
    }

    public static void Tick()
    {
        if (Time.unscaledTime < _next) return;
        _next = Time.unscaledTime + 0.25f;
        int open = All;
        if (_on && ApSaves.OnMatchingSave && GameBridge.InGame && !ApSaves.AtMenu)
        {
            open = 0;
            for (int i = 0; i < 26; i++) if (Has(i)) open |= 1 << i;
        }
        if (open == _open) return;
        _open = open;
        Redraw();
    }

    static void Redraw()
    {
        _typed.Clear();
        int n = 0;
        foreach (var t in GameBridge.FindAll<TMP_Text>())
        {
            if (t == null || !t.gameObject.scene.IsValid() || !t.isActiveAndEnabled) continue;
            try { t.ForceMeshUpdate(false, true); n++; }
            catch (Exception e) { Plugin.LogOnce("Randomize Letters, redraw: " + e.Message); }
        }
        Plugin.Logger.LogInfo($"Randomize Letters: {(Hiding ? Summary() : "nothing hidden")}, {n} texts drawn again");
    }

    static int LetterOf(uint c)
    {
        if (c < 128) return c >= 'a' && c <= 'z' ? (int)c - 'a' : c >= 'A' && c <= 'Z' ? (int)c - 'A' : -1;
        if (c >= 0x250) return -1;
        if (_base == null)
        {
            var table = new sbyte[0x250];
            for (int i = 0; i < table.Length; i++)
            {
                table[i] = -1;
                if (i < 128) continue;
                char plain = '\0';
                try { plain = ((char)i).ToString().Normalize(NormalizationForm.FormD)[0]; } catch { }
                plain = (char)i switch { 'ß' => 's', 'ø' or 'Ø' or 'œ' or 'Œ' => 'o', 'æ' or 'Æ' => 'a', 'ł' or 'Ł' => 'l', 'đ' or 'Đ' => 'd', 'ı' => 'i', _ => plain };
                if (plain < 128) table[i] = (sbyte)LetterOf(plain);
            }
            _base = table;
        }
        return _base[c];
    }

    static bool Locked(uint c)
    {
        int i = LetterOf(c);
        return i >= 0 && (_open & (1 << i)) == 0;
    }

    public static string Hide(string text)
    {
        if (!Hiding || string.IsNullOrEmpty(text)) return text;
        var sb = new StringBuilder(text.Length);
        foreach (char c in text) if (!Locked(c)) sb.Append(c);
        return sb.ToString();
    }

    static bool IsTyped(TMP_Text text)
    {
        if (_typed.TryGetValue(text.Pointer, out bool typed)) return typed;
        if (_typed.Count > 5000) _typed.Clear();
        var box = text.GetComponentInParent<TMP_InputField>();
        return _typed[text.Pointer] = box != null && box.textComponent != null && box.textComponent.Pointer == text.Pointer;
    }

    [HarmonyPatch(typeof(TMP_Text), nameof(TMP_Text.PopulateTextProcessingArray))]
    static class TextPatch
    {
        static void Postfix(TMP_Text __instance)
        {
            if (!Hiding) return;
            try
            {
                var chars = __instance.m_TextProcessingArray;
                if (chars == null || IsTyped(__instance)) return;
                int length = chars.Length, end = 0;
                while (end < length && chars[end].unicode != 0) end++;
                int to = 0;
                for (int from = 0; from < end; from++)
                {
                    var c = chars[from];
                    if (c.unicode == '<')
                    {
                        int close = TagEnd(chars, from, end);
                        for (; from < close; from++) chars[to++] = chars[from];
                        if (close > 0) { chars[to++] = chars[from]; continue; }
                    }
                    if (Locked(c.unicode)) continue;
                    if (to != from) chars[to] = c;
                    to++;
                }
                if (to == end) return;
                for (int i = to; i < end; i++) { var gone = chars[i]; gone.unicode = 0; chars[i] = gone; }
                __instance.m_InternalTextProcessingArraySize = to;
                if (_logged) return;
                _logged = true;
                Plugin.Logger.LogInfo($"Randomize Letters: hiding works, first text went from {end} to {to} characters");
            }
            catch (Exception e) { Plugin.LogOnce("Randomize Letters: " + e.Message); }
        }

        static int TagEnd(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<TMP_Text.TextProcessingElement> chars, int start, int end)
        {
            if (start + 1 >= end) return 0;
            uint first = chars[start + 1].unicode;
            if (first != '/' && first != '#' && LetterOf(first) < 0) return 0;
            for (int i = start + 1; i < end && i < start + 128; i++)
            {
                if (chars[i].unicode == '>') return i;
                if (chars[i].unicode == '<') return 0;
            }
            return 0;
        }
    }
}
