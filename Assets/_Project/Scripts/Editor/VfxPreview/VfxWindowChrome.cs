using System;
using System.Runtime.InteropServices;
using UnityEditor;

/// <summary>
/// 떼어 낸(플로팅) 에디터 창의 Windows 최소화 버튼을 켜고, 최소화된 창을 되살린다. Windows 에디터에서만 동작(그 외 OS는 아무것도 안 함).
/// Unity가 플로팅 창을 최소화 버튼 없이 만들기 때문에 창 스타일에 WS_MINIMIZEBOX를 더한다.
/// </summary>
public static class VfxWindowChrome
{
    const int GWL_STYLE = -16, SW_RESTORE = 9;
    const long WS_MINIMIZEBOX = 0x00020000L;
    const uint SWP_FLAGS = 0x0001 | 0x0002 | 0x0004 | 0x0020;   // NOSIZE | NOMOVE | NOZORDER | FRAMECHANGED

#if UNITY_EDITOR_WIN
    delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr lParam);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr hWnd, System.Text.StringBuilder s, int max);
    [DllImport("user32.dll")] static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int index);
    [DllImport("user32.dll")] static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int index, IntPtr value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd, int cmd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hWnd, uint cmd);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);

    /// <summary>이 Unity 프로세스에서 제목이 title인 최상위 창(플로팅 창). 도킹돼 있으면 없음.</summary>
    static IntPtr Find(string title)
    {
        uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        var found = IntPtr.Zero;
        var sb = new System.Text.StringBuilder(256);
        EnumWindows((h, _) =>
        {
            GetWindowThreadProcessId(h, out var pid);
            if (pid != me) return true;
            sb.Length = 0; GetWindowText(h, sb, sb.Capacity);
            if (sb.ToString() != title) return true;
            found = h; return false;
        }, IntPtr.Zero);
        return found;
    }

    public static bool EnableMinimize(EditorWindow w)
    {
        if (w == null || w.docked) return false;
        var h = Find(w.titleContent.text);
        if (h == IntPtr.Zero) return false;
        long style = GetWindowLongPtr(h, GWL_STYLE).ToInt64();
        if ((style & WS_MINIMIZEBOX) != 0) return true;
        SetWindowLongPtr(h, GWL_STYLE, new IntPtr(style | WS_MINIMIZEBOX));
        SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, SWP_FLAGS);
        return true;
    }

    public static void Restore(EditorWindow w)
    {
        var h = w == null || w.docked ? IntPtr.Zero : Find(w.titleContent.text);
        if (h != IntPtr.Zero && IsIconic(h)) ShowWindow(h, SW_RESTORE);
    }

    /// <summary>검증용: 창 핸들 상태(스타일에 최소화 버튼이 있는지, 최소화됐는지).</summary>
    public static string Describe(EditorWindow w)
    {
        var h = w == null || w.docked ? IntPtr.Zero : Find(w.titleContent.text);
        if (h == IntPtr.Zero) return "floating window not found (docked=" + (w != null && w.docked) + ")";
        return "minBox=" + ((GetWindowLongPtr(h, GWL_STYLE).ToInt64() & WS_MINIMIZEBOX) != 0) + " iconic=" + IsIconic(h);
    }

    /// <summary>검증용: 최소화 버튼을 누른 것과 같은 메시지(WM_SYSCOMMAND/SC_MINIMIZE).</summary>
    public static string MinimizeForTest(EditorWindow w)
    {
        var h = Find(w.titleContent.text); if (h == IntPtr.Zero) return "no hwnd";
        SendMessage(h, 0x0112, new IntPtr(0xF020), IntPtr.Zero);
        return "owner=" + GetWindow(h, 4) + " iconic=" + IsIconic(h) + " visible=" + IsWindowVisible(h);
    }
#else
    public static bool EnableMinimize(EditorWindow w) => false;
    public static void Restore(EditorWindow w) { }
    public static string Describe(EditorWindow w) => "not windows";
    public static string MinimizeForTest(EditorWindow w) => "not windows";
#endif
}
