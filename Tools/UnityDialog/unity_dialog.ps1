# Lists windows/dialog buttons of a Unity editor process and optionally clicks one.
# powershell -NoProfile -ExecutionPolicy Bypass -File Tools/UnityDialog/unity_dialog.ps1 -UnityPid PID [-Click Reload]
param([int]$UnityPid,[string]$Click='')
Add-Type @"
using System;using System.Text;using System.Collections.Generic;using System.Runtime.InteropServices;
public class D{ delegate bool P(IntPtr h,IntPtr l); [DllImport("user32.dll")] static extern bool EnumWindows(P p,IntPtr l); [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr w,P p,IntPtr l); [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h); [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder s,int n); [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder s,int n); [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint p); [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);
static string T(IntPtr h){var t=new StringBuilder(600);GetWindowText(h,t,600);return t.ToString();} static string C(IntPtr h){var t=new StringBuilder(100);GetClassName(h,t,100);return t.ToString();}
public static List<string> Run(uint pid,string click){var r=new List<string>(); EnumWindows((h,l)=>{uint p;GetWindowThreadProcessId(h,out p); if(p!=pid||!IsWindowVisible(h))return true; r.Add("WIN "+C(h)+" | "+T(h)); if(C(h)=="#32770") EnumChildWindows(h,(c,m)=>{ r.Add("   "+C(c)+" | "+T(c)); if(click!=""&&C(c)=="Button"&&T(c).Replace("&","")==click){PostMessage(c,0x00F5,IntPtr.Zero,IntPtr.Zero); r.Add("   >>> clicked "+click);} return true;},IntPtr.Zero); return true;},IntPtr.Zero); return r;} }
"@
[D]::Run([uint32]$UnityPid,$Click)
