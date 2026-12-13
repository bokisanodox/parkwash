using UnityEngine;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
#endif

// prozor igre se uvijek moze razvlaciti misem (i maksimizirati), cak i ako ga launcher pokrene kao zakljucan.
// samo kad je igra u prozoru; Alt+Enter i dalje prebacuje na cijeli ekran
public class WindowFix : MonoBehaviour
{
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    const int GWL_STYLE = -16;
    const long WS_CAPTION = 0x00C00000, WS_SYSMENU = 0x00080000, WS_THICKFRAME = 0x00040000,
               WS_MINIMIZEBOX = 0x00020000, WS_MAXIMIZEBOX = 0x00010000, WS_POPUP = 0x80000000;
    const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOZORDER = 0x4, SWP_FRAMECHANGED = 0x20, SWP_NOACTIVATE = 0x10;

    delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint threadId, EnumProc proc, IntPtr lParam);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, System.Text.StringBuilder s, int n);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);

    IntPtr hwnd;
    float nextCheck;

    void Start()
    {
        Debug.Log("parkwash: pokrenuto s: " + string.Join(" ", Environment.GetCommandLineArgs()));
        // ako je launcher pokrenuo kao "popup" bez okvira, prebaci u normalan prozor
        if (Screen.fullScreenMode == FullScreenMode.Windowed) Fix();
    }

    void Update()
    {
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + 1f;          // Unity zna vratiti stil kad se mijenja nacin prikaza
        if (Screen.fullScreenMode == FullScreenMode.Windowed) Fix();
    }

    void Fix()
    {
        if (hwnd == IntPtr.Zero) hwnd = FindUnityWindow();
        if (hwnd == IntPtr.Zero) return;
        long style = GetWindowLongPtr(hwnd, GWL_STYLE).ToInt64();
        long want = (style & ~WS_POPUP) | WS_CAPTION | WS_SYSMENU | WS_THICKFRAME | WS_MINIMIZEBOX | WS_MAXIMIZEBOX;
        if (want == style) return;
        SetWindowLongPtr(hwnd, GWL_STYLE, new IntPtr(want));
        SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
    }

    static IntPtr FindUnityWindow()
    {
        IntPtr found = IntPtr.Zero;
        var sb = new System.Text.StringBuilder(64);
        EnumThreadWindows(GetCurrentThreadId(), (h, l) =>
        {
            sb.Length = 0;
            GetClassName(h, sb, sb.Capacity);
            if (sb.ToString() == "UnityWndClass") { found = h; return false; }
            return true;
        }, IntPtr.Zero);
        return found;
    }
#endif
}
