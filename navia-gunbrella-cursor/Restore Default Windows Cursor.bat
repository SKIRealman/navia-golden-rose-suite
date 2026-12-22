@echo off
powershell -NoProfile -Command "Add-Type -TypeDefinition 'using System; using System.Runtime.InteropServices; public static class C { [DllImport(\"user32.dll\")] public static extern bool SystemParametersInfo(uint a, uint b, IntPtr c, uint d); }'; [C]::SystemParametersInfo(0x0057, 0, [IntPtr]::Zero, 2) | Out-Null"
echo Default Windows cursors restored.
pause
