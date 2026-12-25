using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace GlideDeckHost
{
    static class Win32Input
    {
        public const uint INPUT_MOUSE = 0;
        public const uint INPUT_KEYBOARD = 1;

        public const uint MOUSEEVENTF_MOVE = 0x0001;
        public const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        public const uint MOUSEEVENTF_LEFTUP = 0x0004;
        public const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
        public const uint MOUSEEVENTF_RIGHTUP = 0x0010;
        public const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
        public const uint MOUSEEVENTF_MIDDLEUP = 0x0040;
        public const uint MOUSEEVENTF_WHEEL = 0x0800;
        public const uint MOUSEEVENTF_HWHEEL = 0x1000;
        public const uint MOUSEEVENTF_VIRTUALDESK = 0x4000;
        public const uint MOUSEEVENTF_ABSOLUTE = 0x8000;

        public const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        public const uint KEYEVENTF_KEYUP = 0x0002;
        public const uint KEYEVENTF_UNICODE = 0x0004;

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public UIntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public UIntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HARDWAREINPUT
        {
            public uint uMsg;
            public ushort wParamL;
            public ushort wParamH;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct INPUTUNION
        {
            [FieldOffset(0)]
            public MOUSEINPUT mi;
            [FieldOffset(0)]
            public KEYBDINPUT ki;
            [FieldOffset(0)]
            public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct INPUT
        {
            public uint type;
            public INPUTUNION u;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct GUITHREADINFO
        {
            public int cbSize;
            public int flags;
            public IntPtr hwndActive;
            public IntPtr hwndFocus;
            public IntPtr hwndCapture;
            public IntPtr hwndMenuOwner;
            public IntPtr hwndMoveSize;
            public IntPtr hwndCaret;
            public RECT rcCaret;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct CURSORINFO
        {
            public int cbSize;
            public int flags;
            public IntPtr hCursor;
            public POINT ptScreenPos;
        }

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        public static extern bool SetCursorPos(int X, int Y);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll")]
        public static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll")]
        public static extern short VkKeyScanW(char ch);

        [DllImport("user32.dll")]
        public static extern bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO lpgui);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassNameW(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern bool GetCursorInfo(ref CURSORINFO pci);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr LoadCursorW(IntPtr hInstance, IntPtr lpCursorName);

        [DllImport("kernel32.dll")]
        public static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        public static extern bool SetPriorityClass(IntPtr hProcess, uint dwPriorityClass);

        [DllImport("winmm.dll")]
        public static extern uint timeBeginPeriod(uint uPeriod);

        [DllImport("winmm.dll")]
        public static extern uint timeEndPeriod(uint uPeriod);

        public const uint HIGH_PRIORITY_CLASS = 0x00000080;

        private static readonly IntPtr IBeamCursorHandle = LoadCursorW(IntPtr.Zero, new IntPtr(32513));
        private static readonly int InputSize = Marshal.SizeOf(typeof(INPUT));
        private static readonly object MoveLock = new object();
        private static double accX = 0.0;
        private static double accY = 0.0;
        private static bool hasVirtPos = false;
        private static int virtX = 0;
        private static int virtY = 0;
        private static long lastMoveTicks = 0;

        public static volatile float SpeedMultiplier = 1.0f;
        public static volatile bool UseSendInputMove = false;
        private static volatile bool isLeftDown = false;
        private static volatile bool isRightDown = false;
        private static volatile bool isMiddleDown = false;

        private static readonly Dictionary<string, ushort> VkMap = new Dictionary<string, ushort>(StringComparer.OrdinalIgnoreCase)
        {
            { "escape", 0x1B }, { "esc", 0x1B },
            { "enter", 0x0D }, { "return", 0x0D },
            { "backspace", 0x08 },
            { "tab", 0x09 },
            { " ", 0x20 }, { "space", 0x20 },
            { "arrowup", 0x26 }, { "up", 0x26 },
            { "arrowdown", 0x28 }, { "down", 0x28 },
            { "arrowleft", 0x25 }, { "left", 0x25 },
            { "arrowright", 0x27 }, { "right", 0x27 },
            { "home", 0x24 }, { "end", 0x23 },
            { "pageup", 0x21 }, { "pagedown", 0x22 },
            { "delete", 0x2E }, { "insert", 0x2D },
            { "capslock", 0x14 },
            { "control", 0x11 }, { "ctrl", 0x11 },
            { "alt", 0x12 },
            { "meta", 0x5B }, { "win", 0x5B }, { "command", 0x5B },
            { "shift", 0x10 },
            { "f1", 0x70 }, { "f2", 0x71 }, { "f3", 0x72 }, { "f4", 0x73 },
            { "f5", 0x74 }, { "f6", 0x75 }, { "f7", 0x76 }, { "f8", 0x77 },
            { "f9", 0x78 }, { "f10", 0x79 }, { "f11", 0x7A }, { "f12", 0x7B }
        };

        private static readonly HashSet<string> ExtendedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "arrowup", "up", "arrowdown", "down", "arrowleft", "left", "arrowright", "right",
            "home", "end", "pageup", "pagedown", "delete", "insert", "meta", "win", "command"
        };

        public static void MoveRelative(double dx, double dy)
        {
            int ix;
            int iy;
            int tx = 0;
            int ty = 0;
            int vx = 0;
            int vy = 0;
            int vw = 1;
            int vh = 1;
            bool useRaw = UseSendInputMove;

            lock (MoveLock)
            {
                accX += dx * SpeedMultiplier;
                accY += dy * SpeedMultiplier;
                ix = (int)accX;
                iy = (int)accY;
                accX -= ix;
                accY -= iy;
                if (ix == 0 && iy == 0) return;

                if (!useRaw)
                {
                    vx = GetSystemMetrics(76);
                    vy = GetSystemMetrics(77);
                    vw = Math.Max(1, GetSystemMetrics(78));
                    vh = Math.Max(1, GetSystemMetrics(79));

                    long now = System.Diagnostics.Stopwatch.GetTimestamp();
                    double elapsedMs = lastMoveTicks > 0
                        ? (now - lastMoveTicks) * 1000.0 / System.Diagnostics.Stopwatch.Frequency
                        : 999.0;

                    POINT pt;
                    bool gotPt = GetCursorPos(out pt);
                    if (!hasVirtPos || elapsedMs > 45.0)
                    {
                        if (gotPt)
                        {
                            virtX = pt.X;
                            virtY = pt.Y;
                            hasVirtPos = true;
                        }
                    }
                    else if (elapsedMs > 15.0 && gotPt)
                    {
                        if (Math.Abs(pt.X - virtX) > 3 || Math.Abs(pt.Y - virtY) > 3)
                        {
                            virtX = pt.X;
                            virtY = pt.Y;
                        }
                    }

                    if (!hasVirtPos) return;
                    tx = Math.Max(vx, Math.Min(vx + vw - 1, virtX + ix));
                    ty = Math.Max(vy, Math.Min(vy + vh - 1, virtY + iy));
                    virtX = tx;
                    virtY = ty;
                    lastMoveTicks = now;
                }
                else
                {
                    hasVirtPos = false;
                }
            }

            if (useRaw)
            {
                INPUT inp = new INPUT();
                inp.type = INPUT_MOUSE;
                inp.u.mi.dx = ix;
                inp.u.mi.dy = iy;
                inp.u.mi.dwFlags = MOUSEEVENTF_MOVE;
                if (SendInput(1, new INPUT[] { inp }, InputSize) == 0)
                {
                    HostStats.ErrorMessage = "Input blocked (target app may run as Admin)";
                }
            }
            else
            {
                int absX = (int)Math.Round((tx - vx + 0.5) * 65536.0 / vw);
                int absY = (int)Math.Round((ty - vy + 0.5) * 65536.0 / vh);
                if (absX < 0) absX = 0;
                if (absX > 65535) absX = 65535;
                if (absY < 0) absY = 0;
                if (absY > 65535) absY = 65535;

                INPUT inp = new INPUT();
                inp.type = INPUT_MOUSE;
                inp.u.mi.dx = absX;
                inp.u.mi.dy = absY;
                inp.u.mi.dwFlags = MOUSEEVENTF_MOVE | MOUSEEVENTF_ABSOLUTE | MOUSEEVENTF_VIRTUALDESK;
                if (SendInput(1, new INPUT[] { inp }, InputSize) == 0)
                {
                    HostStats.ErrorMessage = (isLeftDown || isRightDown || isMiddleDown)
                        ? "Drag blocked (target app may run as Admin)"
                        : "Mouse blocked (target app may run as Admin)";
                }
            }
        }

        private static void SendMouseFlag(uint flag, uint mouseData)
        {
            INPUT inp = new INPUT();
            inp.type = INPUT_MOUSE;
            inp.u.mi.dwFlags = flag;
            inp.u.mi.mouseData = mouseData;
            if (SendInput(1, new INPUT[] { inp }, InputSize) == 0)
            {
                HostStats.ErrorMessage = "Click blocked (target app may run as Admin)";
            }
        }

        public static void Click(string button, string action)
        {
            string b = (button ?? "left").ToLowerInvariant();
            string a = (action ?? "click").ToLowerInvariant();
            uint downFlag = MOUSEEVENTF_LEFTDOWN;
            uint upFlag = MOUSEEVENTF_LEFTUP;
            if (b == "right") { downFlag = MOUSEEVENTF_RIGHTDOWN; upFlag = MOUSEEVENTF_RIGHTUP; }
            else if (b == "middle") { downFlag = MOUSEEVENTF_MIDDLEDOWN; upFlag = MOUSEEVENTF_MIDDLEUP; }

            if (a == "down")
            {
                if (b == "right") isRightDown = true;
                else if (b == "middle") isMiddleDown = true;
                else isLeftDown = true;
                SendMouseFlag(downFlag, 0);
            }
            else if (a == "up")
            {
                if (b == "right") isRightDown = false;
                else if (b == "middle") isMiddleDown = false;
                else isLeftDown = false;
                SendMouseFlag(upFlag, 0);
            }
            else if (a == "dblclick")
            {
                if (b == "left") isLeftDown = false;
                SendMouseFlag(downFlag, 0);
                SendMouseFlag(upFlag, 0);
                SendMouseFlag(downFlag, 0);
                SendMouseFlag(upFlag, 0);
            }
            else
            {
                if (b == "left") isLeftDown = false;
                SendMouseFlag(downFlag, 0);
                SendMouseFlag(upFlag, 0);
            }
        }

        public static void ReleaseAllMouseButtons()
        {
            if (isLeftDown)
            {
                isLeftDown = false;
                SendMouseFlag(MOUSEEVENTF_LEFTUP, 0);
            }
            if (isRightDown)
            {
                isRightDown = false;
                SendMouseFlag(MOUSEEVENTF_RIGHTUP, 0);
            }
            if (isMiddleDown)
            {
                isMiddleDown = false;
                SendMouseFlag(MOUSEEVENTF_MIDDLEUP, 0);
            }
        }

        public static void Scroll(double dx, double dy)
        {
            if (Math.Abs(dy) > 0.001)
            {
                int wy = (int)Math.Round(-dy * 4.0);
                if (wy == 0) wy = dy > 0 ? -1 : 1;
                SendMouseFlag(MOUSEEVENTF_WHEEL, unchecked((uint)wy));
            }
            if (Math.Abs(dx) > 0.001)
            {
                int wx = (int)Math.Round(dx * 4.0);
                if (wx == 0) wx = dx > 0 ? 1 : -1;
                SendMouseFlag(MOUSEEVENTF_HWHEEL, unchecked((uint)wx));
            }
        }

        public static void Zoom(double delta)
        {
            if (Math.Abs(delta) < 0.01) return;
            int steps = (int)Math.Round(Math.Abs(delta) / 20.0);
            if (steps < 1) steps = 1;
            if (steps > 5) steps = 5;
            uint dir = delta > 0 ? 120u : unchecked((uint)(-120));
            SendKeyVk(0x11, false, false);
            try
            {
                for (int i = 0; i < steps; i++)
                {
                    SendMouseFlag(MOUSEEVENTF_WHEEL, dir);
                }
            }
            finally
            {
                SendKeyVk(0x11, true, false);
            }
        }

        private static bool TryGetVk(string key, out ushort vk, out bool extended)
        {
            vk = 0;
            extended = false;
            if (string.IsNullOrEmpty(key)) return false;
            ushort mapped;
            if (VkMap.TryGetValue(key, out mapped))
            {
                vk = mapped;
                extended = ExtendedKeys.Contains(key);
                return true;
            }
            if (key.Length == 1)
            {
                short scan = VkKeyScanW(key[0]);
                if (scan != -1)
                {
                    vk = (ushort)(scan & 0xFF);
                    return true;
                }
            }
            return false;
        }

        private static void SendKeyVk(ushort vk, bool keyUp, bool extended)
        {
            uint flags = 0;
            if (extended) flags |= KEYEVENTF_EXTENDEDKEY;
            if (keyUp) flags |= KEYEVENTF_KEYUP;
            INPUT inp = new INPUT();
            inp.type = INPUT_KEYBOARD;
            inp.u.ki.wVk = vk;
            inp.u.ki.dwFlags = flags;
            SendInput(1, new INPUT[] { inp }, InputSize);
        }

        public static void PressKey(string key, List<string> mods)
        {
            ushort vk;
            bool ext;
            if (!TryGetVk(key, out vk, out ext)) return;

            bool isMod = (vk == 0x10 || vk == 0x11 || vk == 0x12 || vk == 0x5B);
            List<ushort> modVks = new List<ushort>();
            if (!isMod && mods != null)
            {
                for (int i = 0; i < mods.Count; i++)
                {
                    ushort mvk;
                    bool mext;
                    if (TryGetVk(mods[i], out mvk, out mext))
                    {
                        modVks.Add(mvk);
                        SendKeyVk(mvk, false, mext);
                    }
                }
            }
            try
            {
                SendKeyVk(vk, false, ext);
                SendKeyVk(vk, true, ext);
            }
            finally
            {
                for (int i = modVks.Count - 1; i >= 0; i--)
                {
                    SendKeyVk(modVks[i], true, modVks[i] == 0x5B);
                }
            }
        }

        public static bool TypeText(string text)
        {
            if (string.IsNullOrEmpty(text)) return true;
            uint totalSent = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == '\r') continue;
                if (ch == '\n') { PressKey("enter", null); totalSent++; continue; }
                if (ch == '\t') { PressKey("tab", null); totalSent++; continue; }

                INPUT dn = new INPUT();
                dn.type = INPUT_KEYBOARD;
                dn.u.ki.wVk = 0;
                dn.u.ki.wScan = ch;
                dn.u.ki.dwFlags = KEYEVENTF_UNICODE;

                INPUT up = new INPUT();
                up.type = INPUT_KEYBOARD;
                up.u.ki.wVk = 0;
                up.u.ki.wScan = ch;
                up.u.ki.dwFlags = KEYEVENTF_UNICODE | KEYEVENTF_KEYUP;

                totalSent += SendInput(1, new INPUT[] { dn }, InputSize);
                totalSent += SendInput(1, new INPUT[] { up }, InputSize);
            }
            return totalSent > 0;
        }

        private static bool uiaInitTried = false;
        private static PropertyInfo uiaFocusedProp = null;
        private static PropertyInfo uiaCurrentProp = null;
        private static PropertyInfo uiaControlTypeProp = null;
        private static PropertyInfo uiaProgNameProp = null;
        private static object uiaValuePatternObj = null;
        private static MethodInfo uiaTryGetPatternMethod = null;
        private static PropertyInfo uiaVpCurrentProp = null;
        private static PropertyInfo uiaVpIsReadOnlyProp = null;

        private static void EnsureUia()
        {
            if (uiaInitTried) return;
            uiaInitTried = true;
            try
            {
                Assembly uiaAsm = Assembly.Load("UIAutomationClient, Version=4.0.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35");
                Assembly uiaTypesAsm = Assembly.Load("UIAutomationTypes, Version=4.0.0.0, Culture=neutral, PublicKeyToken=31bf3856ad364e35");
                if (uiaAsm == null || uiaTypesAsm == null) return;

                Type aeType = uiaAsm.GetType("System.Windows.Automation.AutomationElement");
                Type aeInfoType = uiaAsm.GetType("System.Windows.Automation.AutomationElement+AutomationElementInformation");
                Type ctType = uiaTypesAsm.GetType("System.Windows.Automation.ControlType");
                Type apType = uiaTypesAsm.GetType("System.Windows.Automation.AutomationPattern");
                Type vpType = uiaAsm.GetType("System.Windows.Automation.ValuePattern");
                Type vpInfoType = uiaAsm.GetType("System.Windows.Automation.ValuePattern+ValuePatternInformation");
                if (aeType == null || aeInfoType == null || ctType == null) return;

                uiaFocusedProp = aeType.GetProperty("FocusedElement", BindingFlags.Public | BindingFlags.Static);
                uiaCurrentProp = aeType.GetProperty("Current", BindingFlags.Public | BindingFlags.Instance);
                uiaControlTypeProp = aeInfoType.GetProperty("ControlType", BindingFlags.Public | BindingFlags.Instance);
                uiaProgNameProp = ctType.GetProperty("ProgrammaticName", BindingFlags.Public | BindingFlags.Instance);

                if (vpType != null && apType != null && vpInfoType != null)
                {
                    FieldInfo patField = vpType.GetField("Pattern", BindingFlags.Public | BindingFlags.Static);
                    if (patField != null) uiaValuePatternObj = patField.GetValue(null);
                    uiaTryGetPatternMethod = aeType.GetMethod("TryGetCurrentPattern", new Type[] { apType, typeof(object).MakeByRefType() });
                    uiaVpCurrentProp = vpType.GetProperty("Current", BindingFlags.Public | BindingFlags.Instance);
                    uiaVpIsReadOnlyProp = vpInfoType.GetProperty("IsReadOnly", BindingFlags.Public | BindingFlags.Instance);
                }
            }
            catch { }
        }

        public static bool IsCursorIBeam()
        {
            try
            {
                CURSORINFO ci = new CURSORINFO();
                ci.cbSize = Marshal.SizeOf(typeof(CURSORINFO));
                if (GetCursorInfo(ref ci) && ci.hCursor != IntPtr.Zero && IBeamCursorHandle != IntPtr.Zero)
                {
                    return ci.hCursor == IBeamCursorHandle;
                }
            }
            catch { }
            return false;
        }

        public static bool IsTextInputFocused(bool cursorWasIBeam)
        {
            try
            {
                GUITHREADINFO gti = new GUITHREADINFO();
                gti.cbSize = Marshal.SizeOf(typeof(GUITHREADINFO));
                if (GetGUIThreadInfo(0, ref gti))
                {
                    bool hasCaret = gti.hwndCaret != IntPtr.Zero ||
                        (gti.flags & 0x0001) != 0 ||
                        (gti.rcCaret.Right > gti.rcCaret.Left || gti.rcCaret.Bottom > gti.rcCaret.Top);
                    if (hasCaret) return true;

                    if (gti.hwndFocus != IntPtr.Zero)
                    {
                        StringBuilder sb = new StringBuilder(128);
                        int len = GetClassNameW(gti.hwndFocus, sb, sb.Capacity);
                        if (len > 0)
                        {
                            string cls = sb.ToString();
                            if (cls.IndexOf("Edit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                cls.IndexOf("RichEdit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                cls.IndexOf("Scintilla", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                cls.IndexOf("TextBox", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                return true;
                            }
                        }
                    }
                }
            }
            catch { }

            try
            {
                EnsureUia();
                if (uiaFocusedProp != null && uiaCurrentProp != null && uiaControlTypeProp != null && uiaProgNameProp != null)
                {
                    object focused = uiaFocusedProp.GetValue(null, null);
                    if (focused != null)
                    {
                        object currentInfo = uiaCurrentProp.GetValue(focused, null);
                        object ctObj = uiaControlTypeProp.GetValue(currentInfo, null);
                        string ctName = uiaProgNameProp.GetValue(ctObj, null) as string;
                        if (ctName == "ControlType.Edit") return true;

                        if (uiaValuePatternObj != null && uiaTryGetPatternMethod != null && uiaVpCurrentProp != null && uiaVpIsReadOnlyProp != null)
                        {
                            object[] args = new object[] { uiaValuePatternObj, null };
                            bool hasVp = (bool)uiaTryGetPatternMethod.Invoke(focused, args);
                            if (hasVp && args[1] != null)
                            {
                                object vpCur = uiaVpCurrentProp.GetValue(args[1], null);
                                bool isReadOnly = (bool)uiaVpIsReadOnlyProp.GetValue(vpCur, null);
                                if (!isReadOnly) return true;
                            }
                        }

                        if (cursorWasIBeam && (ctName == "ControlType.Document" || ctName == "ControlType.Custom"))
                        {
                            return true;
                        }
                    }
                }
            }
            catch { }

            if (cursorWasIBeam && IsCursorIBeam()) return true;
            return false;
        }
    }

    static class HostStats
    {
        public static long MoveCount = 0;
        public static long LastMoveTicks = 0;
        public static double MaxGapMs = 0.0;
        public static volatile string LastChannel = "Idle";
        public static volatile string ConnectedDevice = "Waiting for phone...";
        public static volatile string ErrorMessage = "";
        public static volatile bool IsConnected = false;
        public static int ActiveClients = 0;

        private static readonly object GapLock = new object();

        public static void RecordMove(string channel)
        {
            LastChannel = channel;
            Interlocked.Increment(ref MoveCount);
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            long prev = Interlocked.Exchange(ref LastMoveTicks, now);
            if (prev > 0)
            {
                double gapMs = (now - prev) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                if (gapMs > 0.0 && gapMs < 1500.0)
                {
                    lock (GapLock)
                    {
                        if (gapMs > MaxGapMs) MaxGapMs = gapMs;
                    }
                }
            }
        }

        public static void SnapshotAndReset(out long moves, out double maxGap)
        {
            moves = Interlocked.Exchange(ref MoveCount, 0);
            lock (GapLock)
            {
                maxGap = MaxGapMs;
                MaxGapMs = 0.0;
            }
        }
    }

    class GlideDeckServer
    {
        public readonly int WsPort;
        public readonly int UdpPort;
        public readonly string RoomCode;
        private volatile bool running = false;
        private TcpListener tcpListener;
        private UdpClient udpClient;
        private Thread tcpThread;
        private Thread udpThread;

        public GlideDeckServer(int wsPort, int udpPort, string roomCode)
        {
            WsPort = wsPort;
            UdpPort = udpPort;
            RoomCode = roomCode;
        }

        public void Start()
        {
            if (running) return;
            running = true;

            udpThread = new Thread(RunUdpLoop);
            udpThread.IsBackground = true;
            udpThread.Priority = ThreadPriority.Highest;
            udpThread.Start();

            tcpThread = new Thread(RunTcpLoop);
            tcpThread.IsBackground = true;
            tcpThread.Start();
        }

        public void Stop()
        {
            running = false;
            try { if (tcpListener != null) tcpListener.Stop(); } catch { }
            try { if (udpClient != null) udpClient.Close(); } catch { }
        }

        private static bool TryParseUdpPacket(byte[] data, out byte kind, out double dx, out double dy)
        {
            kind = 0;
            dx = 0.0;
            dy = 0.0;
            if (data == null || data.Length == 0) return false;
            if (data.Length == 9 && (data[0] == (byte)'M' || data[0] == (byte)'S'))
            {
                kind = data[0];
                dx = ReadBigEndianFloat(data, 1);
                dy = ReadBigEndianFloat(data, 5);
                return !double.IsNaN(dx) && !double.IsNaN(dy) && !double.IsInfinity(dx) && !double.IsInfinity(dy);
            }
            string text = Encoding.UTF8.GetString(data).Trim();
            string[] parts = text.Split(' ');
            if (parts.Length >= 3 &&
                double.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out dx) &&
                double.TryParse(parts[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out dy))
            {
                if (parts[0] == "M") { kind = (byte)'M'; return true; }
                if (parts[0] == "S") { kind = (byte)'S'; return true; }
            }
            return false;
        }

        private void RunUdpLoop()
        {
            try
            {
                udpClient = new UdpClient(UdpPort);
                udpClient.Client.ReceiveBufferSize = 524288;
                try { udpClient.Client.IOControl(-1744830452, new byte[] { 0 }, null); } catch { }
                IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                while (running)
                {
                    byte[] data;
                    try
                    {
                        data = udpClient.Receive(ref remote);
                    }
                    catch (SocketException sex)
                    {
                        if (!running) break;
                        if (sex.SocketErrorCode == SocketError.ConnectionReset || sex.SocketErrorCode == SocketError.WouldBlock)
                        {
                            continue;
                        }
                        HostStats.ErrorMessage = "UDP :" + UdpPort + " error: " + sex.Message + " (close Python or old host)";
                        break;
                    }

                    double moveDx = 0.0;
                    double moveDy = 0.0;
                    double scrollDx = 0.0;
                    double scrollDy = 0.0;
                    int movePackets = 0;

                    byte kind;
                    double px;
                    double py;
                    if (TryParseUdpPacket(data, out kind, out px, out py))
                    {
                        if (kind == (byte)'M') { moveDx += px; moveDy += py; movePackets++; }
                        else if (kind == (byte)'S') { scrollDx += px; scrollDy += py; }
                    }

                    // Coalesce any buffered datagrams waiting in socket queue to prevent backlog teleports
                    int drained = 0;
                    while (running && drained < 64 && udpClient.Client != null && udpClient.Client.Available > 0)
                    {
                        byte[] extra;
                        try
                        {
                            extra = udpClient.Receive(ref remote);
                        }
                        catch
                        {
                            break;
                        }
                        if (TryParseUdpPacket(extra, out kind, out px, out py))
                        {
                            if (kind == (byte)'M') { moveDx += px; moveDy += py; movePackets++; }
                            else if (kind == (byte)'S') { scrollDx += px; scrollDy += py; }
                        }
                        drained++;
                    }

                    if (movePackets > 0)
                    {
                        Win32Input.MoveRelative(moveDx, moveDy);
                        HostStats.RecordMove("UDP");
                    }
                    if (Math.Abs(scrollDx) > 0.001 || Math.Abs(scrollDy) > 0.001)
                    {
                        Win32Input.Scroll(scrollDx, scrollDy);
                    }
                }
            }
            catch (SocketException sex)
            {
                if (running)
                {
                    HostStats.ErrorMessage = "UDP :" + UdpPort + " error: " + sex.Message + " (close Python or old host)";
                }
            }
            catch (Exception ex)
            {
                if (running)
                {
                    HostStats.ErrorMessage = "UDP error: " + ex.Message;
                }
            }
        }

        private static float ReadBigEndianFloat(byte[] buf, int offset)
        {
            byte[] tmp = new byte[4];
            tmp[0] = buf[offset + 3];
            tmp[1] = buf[offset + 2];
            tmp[2] = buf[offset + 1];
            tmp[3] = buf[offset];
            return BitConverter.ToSingle(tmp, 0);
        }

        private void RunTcpLoop()
        {
            try
            {
                tcpListener = new TcpListener(IPAddress.Any, WsPort);
                tcpListener.Start();
                while (running)
                {
                    TcpClient client = tcpListener.AcceptTcpClient();
                    client.NoDelay = true;
                    client.ReceiveBufferSize = 65536;
                    client.SendBufferSize = 65536;
                    Thread worker = new Thread(new ParameterizedThreadStart(HandleWsClient));
                    worker.IsBackground = true;
                    worker.Priority = ThreadPriority.AboveNormal;
                    worker.Start(client);
                }
            }
            catch (SocketException sex)
            {
                if (running)
                {
                    HostStats.ErrorMessage = "TCP :" + WsPort + " busy/error: " + sex.Message + " (close Python or old host)";
                }
            }
            catch (Exception ex)
            {
                if (running)
                {
                    HostStats.ErrorMessage = "TCP error: " + ex.Message;
                }
            }
        }

        private void HandleWsClient(object state)
        {
            TcpClient client = (TcpClient)state;
            NetworkStream stream = null;
            string remoteStr = "Phone";
            bool counted = false;
            try
            {
                if (client.Client != null && client.Client.RemoteEndPoint != null)
                {
                    remoteStr = client.Client.RemoteEndPoint.ToString();
                }
                stream = client.GetStream();
                stream.ReadTimeout = 5000;
                HostStats.ConnectedDevice = "Incoming TCP from " + remoteStr + "...";

                if (!PerformHandshake(stream))
                {
                    HostStats.ErrorMessage = "Bad WebSocket handshake from " + remoteStr;
                    return;
                }
                stream.ReadTimeout = Timeout.Infinite;

                HostStats.ErrorMessage = "";
                Interlocked.Increment(ref HostStats.ActiveClients);
                counted = true;
                HostStats.IsConnected = true;
                HostStats.ConnectedDevice = "Connected: " + remoteStr;

                JavaScriptSerializer json = new JavaScriptSerializer();
                MemoryStream msgBuffer = new MemoryStream();

                while (running && client.Connected)
                {
                    int b0 = stream.ReadByte();
                    if (b0 < 0) break;
                    int b1 = stream.ReadByte();
                    if (b1 < 0) break;

                    bool fin = (b0 & 0x80) != 0;
                    int opcode = b0 & 0x0F;
                    bool masked = (b1 & 0x80) != 0;
                    long payloadLen = b1 & 0x7F;

                    if (payloadLen == 126)
                    {
                        byte[] ext = ReadExact(stream, 2);
                        if (ext == null) break;
                        payloadLen = (ext[0] << 8) | ext[1];
                    }
                    else if (payloadLen == 127)
                    {
                        byte[] ext = ReadExact(stream, 8);
                        if (ext == null) break;
                        payloadLen = 0;
                        for (int i = 0; i < 8; i++)
                        {
                            payloadLen = (payloadLen << 8) | ext[i];
                        }
                    }

                    byte[] mask = null;
                    if (masked)
                    {
                        mask = ReadExact(stream, 4);
                        if (mask == null) break;
                    }

                    if (payloadLen < 0 || payloadLen > 1048576) break;
                    byte[] payload = payloadLen > 0 ? ReadExact(stream, (int)payloadLen) : new byte[0];
                    if (payload == null) break;
                    if (masked && mask != null)
                    {
                        for (int i = 0; i < payload.Length; i++)
                        {
                            payload[i] = (byte)(payload[i] ^ mask[i % 4]);
                        }
                    }

                    if (opcode == 0x8)
                    {
                        break;
                    }
                    else if (opcode == 0x9)
                    {
                        SendWsFrame(stream, 0xA, payload);
                    }
                    else if (opcode == 0xA)
                    {
                        continue;
                    }
                    else if (opcode == 0x1 || opcode == 0x0)
                    {
                        if (payload.Length > 0) msgBuffer.Write(payload, 0, payload.Length);
                        if (fin)
                        {
                            string raw = Encoding.UTF8.GetString(msgBuffer.ToArray());
                            msgBuffer.SetLength(0);
                            HandleMessage(stream, json, raw, remoteStr);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                if (running)
                {
                    HostStats.ErrorMessage = "Client error (" + remoteStr + "): " + ex.Message;
                }
            }
            finally
            {
                if (counted)
                {
                    int remaining = Interlocked.Decrement(ref HostStats.ActiveClients);
                    if (remaining <= 0)
                    {
                        HostStats.ActiveClients = 0;
                        HostStats.IsConnected = false;
                        HostStats.ConnectedDevice = "Waiting for phone...";
                        HostStats.LastChannel = "Idle";
                        Win32Input.ReleaseAllMouseButtons();
                    }
                }
                try { if (stream != null) stream.Close(); } catch { }
                try { client.Close(); } catch { }
            }
        }

        private void HandleMessage(NetworkStream stream, JavaScriptSerializer json, string raw, string remoteStr)
        {
            Dictionary<string, object> msg;
            try
            {
                msg = json.Deserialize<Dictionary<string, object>>(raw);
            }
            catch
            {
                return;
            }
            if (msg == null) return;

            string type = GetString(msg, "type");
            if (type == "pointer:move")
            {
                Win32Input.MoveRelative(GetDouble(msg, "dx"), GetDouble(msg, "dy"));
                HostStats.RecordMove("WS-TCP");
            }
            else if (type == "pointer:scroll")
            {
                Win32Input.Scroll(GetDouble(msg, "dx"), GetDouble(msg, "dy"));
            }
            else if (type == "pointer:click")
            {
                string button = GetString(msg, "button");
                string action = GetString(msg, "action");
                bool isLeftTap = string.Equals(button, "left", StringComparison.OrdinalIgnoreCase) &&
                    (string.IsNullOrEmpty(action) || action == "click" || action == "dblclick" || action == "up");
                bool wasIBeam = isLeftTap ? Win32Input.IsCursorIBeam() : false;
                Win32Input.Click(button, action);
                if (isLeftTap)
                {
                    ThreadPool.QueueUserWorkItem(delegate(object _)
                    {
                        try
                        {
                            Thread.Sleep(110);
                            if (Win32Input.IsTextInputFocused(wasIBeam))
                            {
                                Dictionary<string, object> focusMsg = new Dictionary<string, object>();
                                focusMsg["type"] = "host:focus";
                                focusMsg["isTextInput"] = true;
                                SendWsText(stream, json.Serialize(focusMsg));
                            }
                        }
                        catch { }
                    });
                }
            }
            else if (type == "pointer:zoom")
            {
                Win32Input.Zoom(GetDouble(msg, "delta"));
            }
            else if (type == "ping")
            {
                object tsVal = msg.ContainsKey("ts") ? msg["ts"] : 0;
                Dictionary<string, object> pong = new Dictionary<string, object>();
                pong["type"] = "pong";
                pong["ts"] = tsVal;
                SendWsText(stream, json.Serialize(pong));
            }
            else if (type == "room:join")
            {
                string code = GetString(msg, "code");
                string name = GetString(msg, "name");
                if (string.IsNullOrEmpty(name)) name = remoteStr;
                HostStats.ConnectedDevice = "Connected: " + name;
                Dictionary<string, object> joined = new Dictionary<string, object>();
                joined["type"] = "room:joined";
                joined["code"] = string.IsNullOrEmpty(code) ? "LAN" : code;
                joined["role"] = "controller";
                joined["hosts"] = 1;
                joined["controllers"] = HostStats.ActiveClients > 0 ? HostStats.ActiveClients : 1;
                joined["udpPort"] = UdpPort;
                SendWsText(stream, json.Serialize(joined));
            }
            else if (type == "key:event")
            {
                string text = GetString(msg, "text");
                if (!string.IsNullOrEmpty(text))
                {
                    if (!Win32Input.TypeText(text))
                    {
                        HostStats.ErrorMessage = "Typing blocked (target app may run as Admin)";
                    }
                }
                else
                {
                    string key = GetString(msg, "key");
                    List<string> mods = ExtractMods(msg.ContainsKey("modifiers") ? msg["modifiers"] as Dictionary<string, object> : null);
                    Win32Input.PressKey(key, mods);
                }
            }
            else if (type == "macro:run")
            {
                if (msg.ContainsKey("steps") && msg["steps"] is IEnumerable)
                {
                    ThreadPool.QueueUserWorkItem(delegate(object _)
                    {
                        RunMacro((IEnumerable)msg["steps"]);
                    });
                }
            }
        }

        private static void RunMacro(IEnumerable steps)
        {
            foreach (object obj in steps)
            {
                Dictionary<string, object> step = obj as Dictionary<string, object>;
                if (step == null) continue;
                string kind = GetString(step, "kind");
                if (kind == "delay")
                {
                    int ms = (int)Math.Min(2000.0, Math.Max(0.0, GetDouble(step, "delayMs")));
                    if (ms > 0) Thread.Sleep(ms);
                }
                else if (kind == "text")
                {
                    string val = GetString(step, "value");
                    if (!string.IsNullOrEmpty(val)) Win32Input.TypeText(val);
                }
                else if (kind == "key" || kind == "chord")
                {
                    string key = GetString(step, "key");
                    List<string> mods = ExtractMods(step.ContainsKey("modifiers") ? step["modifiers"] as Dictionary<string, object> : null);
                    Win32Input.PressKey(key, mods);
                }
            }
        }

        private static List<string> ExtractMods(Dictionary<string, object> dict)
        {
            List<string> mods = new List<string>();
            if (dict == null) return mods;
            if (GetBool(dict, "ctrl")) mods.Add("ctrl");
            if (GetBool(dict, "alt")) mods.Add("alt");
            if (GetBool(dict, "meta")) mods.Add("win");
            if (GetBool(dict, "shift")) mods.Add("shift");
            return mods;
        }

        private static string GetString(Dictionary<string, object> d, string key)
        {
            object v;
            if (d.TryGetValue(key, out v) && v != null) return v.ToString();
            return "";
        }

        private static double GetDouble(Dictionary<string, object> d, string key)
        {
            object v;
            if (!d.TryGetValue(key, out v) || v == null) return 0.0;
            double r;
            if (double.TryParse(v.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out r))
            {
                return r;
            }
            return 0.0;
        }

        private static bool GetBool(Dictionary<string, object> d, string key)
        {
            object v;
            if (!d.TryGetValue(key, out v) || v == null) return false;
            if (v is bool) return (bool)v;
            return v.ToString().Equals("true", StringComparison.OrdinalIgnoreCase);
        }

        private static bool PerformHandshake(NetworkStream stream)
        {
            StringBuilder sb = new StringBuilder();
            byte[] buf = new byte[1];
            while (sb.Length < 8192)
            {
                int n = stream.Read(buf, 0, 1);
                if (n <= 0) return false;
                sb.Append((char)buf[0]);
                if (sb.Length >= 4 &&
                    sb[sb.Length - 4] == '\r' &&
                    sb[sb.Length - 3] == '\n' &&
                    sb[sb.Length - 2] == '\r' &&
                    sb[sb.Length - 1] == '\n')
                {
                    break;
                }
            }
            string headers = sb.ToString();
            string wsKey = null;
            string[] lines = headers.Split(new string[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                int colon = lines[i].IndexOf(':');
                if (colon > 0)
                {
                    string hName = lines[i].Substring(0, colon).Trim();
                    if (hName.Equals("Sec-WebSocket-Key", StringComparison.OrdinalIgnoreCase))
                    {
                        wsKey = lines[i].Substring(colon + 1).Trim();
                        break;
                    }
                }
            }
            if (string.IsNullOrEmpty(wsKey)) return false;

            string acceptSource = wsKey + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";
            SHA1 sha1 = SHA1.Create();
            byte[] hash = sha1.ComputeHash(Encoding.ASCII.GetBytes(acceptSource));
            string accept = Convert.ToBase64String(hash);

            string response =
                "HTTP/1.1 101 Switching Protocols\r\n" +
                "Upgrade: websocket\r\n" +
                "Connection: Upgrade\r\n" +
                "Sec-WebSocket-Accept: " + accept + "\r\n\r\n";
            byte[] resBytes = Encoding.ASCII.GetBytes(response);
            stream.Write(resBytes, 0, resBytes.Length);
            stream.Flush();
            return true;
        }

        private static byte[] ReadExact(NetworkStream stream, int count)
        {
            byte[] data = new byte[count];
            int offset = 0;
            while (offset < count)
            {
                int read = stream.Read(data, offset, count - offset);
                if (read <= 0) return null;
                offset += read;
            }
            return data;
        }

        private static readonly object SendLock = new object();

        private static void SendWsText(NetworkStream stream, string text)
        {
            SendWsFrame(stream, 0x1, Encoding.UTF8.GetBytes(text));
        }

        private static void SendWsFrame(NetworkStream stream, int opcode, byte[] payload)
        {
            MemoryStream ms = new MemoryStream();
            ms.WriteByte((byte)(0x80 | (opcode & 0x0F)));
            if (payload.Length < 126)
            {
                ms.WriteByte((byte)payload.Length);
            }
            else if (payload.Length <= 65535)
            {
                ms.WriteByte(126);
                ms.WriteByte((byte)((payload.Length >> 8) & 0xFF));
                ms.WriteByte((byte)(payload.Length & 0xFF));
            }
            else
            {
                ms.WriteByte(127);
                long len = payload.Length;
                for (int i = 7; i >= 0; i--)
                {
                    ms.WriteByte((byte)((len >> (8 * i)) & 0xFF));
                }
            }
            if (payload.Length > 0) ms.Write(payload, 0, payload.Length);
            byte[] frame = ms.ToArray();
            lock (SendLock)
            {
                stream.Write(frame, 0, frame.Length);
                stream.Flush();
            }
        }
    }

    class HostForm : Form
    {
        private readonly GlideDeckServer server;
        private readonly NotifyIcon trayIcon;
        private readonly Label lblStatus;
        private readonly Label lblStats;
        private readonly Label lblSpeed;
        private readonly System.Windows.Forms.Timer uiTimer;
        private bool allowExit = false;

        public HostForm(string lanIp, string roomCode, int wsPort, int udpPort)
        {
            server = new GlideDeckServer(wsPort, udpPort, roomCode);
            server.Start();

            ThreadPool.QueueUserWorkItem(delegate(object _)
            {
                EnsureFirewallIfAdmin(wsPort, udpPort);
            });

            Text = "GlideDeck Host";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(440, 384);
            BackColor = Color.FromArgb(5, 5, 7);
            ForeColor = Color.FromArgb(244, 244, 248);
            Font = new Font("Segoe UI", 9.5f);

            Color surface = Color.FromArgb(14, 16, 22);
            Color accent = Color.FromArgb(34, 211, 238);
            Color muted = Color.FromArgb(148, 155, 173);

            Label lblTitle = new Label();
            lblTitle.Text = "GlideDeck Windows Host";
            lblTitle.Font = new Font("Segoe UI", 14f, FontStyle.Bold);
            lblTitle.ForeColor = Color.White;
            lblTitle.Location = new Point(20, 16);
            lblTitle.AutoSize = true;
            Controls.Add(lblTitle);

            Label lblSub = new Label();
            lblSub.Text = "Native Win32 · Direct 1:1 input · WS + UDP fast-path";
            lblSub.ForeColor = muted;
            lblSub.Font = new Font("Segoe UI", 8.5f);
            lblSub.Location = new Point(21, 44);
            lblSub.AutoSize = true;
            Controls.Add(lblSub);

            Panel card = new Panel();
            card.BackColor = surface;
            card.Location = new Point(20, 74);
            card.Size = new Size(400, 114);
            Controls.Add(card);

            Label lblUrlTitle = new Label();
            lblUrlTitle.Text = "ANDROID APP SERVER URL";
            lblUrlTitle.ForeColor = muted;
            lblUrlTitle.Font = new Font("Segoe UI", 7.5f, FontStyle.Bold);
            lblUrlTitle.Location = new Point(14, 12);
            lblUrlTitle.AutoSize = true;
            card.Controls.Add(lblUrlTitle);

            TextBox txtUrl = new TextBox();
            txtUrl.Text = "ws://" + lanIp + ":" + wsPort;
            txtUrl.ReadOnly = true;
            txtUrl.TabStop = false;
            txtUrl.BackColor = Color.FromArgb(20, 24, 34);
            txtUrl.ForeColor = accent;
            txtUrl.BorderStyle = BorderStyle.FixedSingle;
            txtUrl.Font = new Font("Consolas", 11.5f, FontStyle.Bold);
            txtUrl.Location = new Point(14, 32);
            txtUrl.Size = new Size(286, 26);
            card.Controls.Add(txtUrl);

            Button btnCopy = new Button();
            btnCopy.Text = "Copy";
            btnCopy.FlatStyle = FlatStyle.Flat;
            btnCopy.BackColor = Color.FromArgb(26, 32, 46);
            btnCopy.ForeColor = Color.White;
            btnCopy.FlatAppearance.BorderColor = Color.FromArgb(44, 52, 70);
            btnCopy.Location = new Point(310, 31);
            btnCopy.Size = new Size(76, 28);
            btnCopy.Click += delegate(object s, EventArgs e)
            {
                Clipboard.SetText(txtUrl.Text);
                btnCopy.Text = "Copied";
            };
            card.Controls.Add(btnCopy);

            Label lblCode = new Label();
            string altIps = GetAlternateLanIps(lanIp);
            if (!string.IsNullOrEmpty(altIps))
            {
                lblCode.Text = "No code needed on Wi-Fi  ·  Other IPs: " + altIps;
            }
            else
            {
                lblCode.Text = "No pairing code needed on local Wi-Fi  ·  UDP :" + udpPort;
            }
            lblCode.Font = new Font("Consolas", 8.5f);
            lblCode.ForeColor = Color.FromArgb(200, 206, 220);
            lblCode.Location = new Point(14, 70);
            lblCode.Size = new Size(372, 34);
            card.Controls.Add(lblCode);

            lblStatus = new Label();
            lblStatus.Text = "Waiting for phone...";
            lblStatus.ForeColor = muted;
            lblStatus.Location = new Point(20, 202);
            lblStatus.Size = new Size(400, 22);
            Controls.Add(lblStatus);

            lblStats = new Label();
            lblStats.Text = "Channel: Idle  ·  0 moves/s  ·  max gap: -- ms";
            lblStats.Font = new Font("Consolas", 8.8f);
            lblStats.ForeColor = Color.FromArgb(180, 190, 206);
            lblStats.Location = new Point(20, 226);
            lblStats.Size = new Size(400, 22);
            Controls.Add(lblStats);

            lblSpeed = new Label();
            lblSpeed.Text = "Speed: 1.0x";
            lblSpeed.ForeColor = Color.White;
            lblSpeed.Location = new Point(20, 266);
            lblSpeed.Size = new Size(88, 22);
            Controls.Add(lblSpeed);

            TrackBar speedBar = new TrackBar();
            speedBar.AutoSize = false;
            speedBar.Minimum = 5;
            speedBar.Maximum = 30;
            speedBar.Value = 10;
            speedBar.TickStyle = TickStyle.None;
            speedBar.BackColor = BackColor;
            speedBar.Location = new Point(110, 262);
            speedBar.Size = new Size(176, 28);
            speedBar.ValueChanged += delegate(object s, EventArgs e)
            {
                float mult = speedBar.Value / 10.0f;
                Win32Input.SpeedMultiplier = mult;
                lblSpeed.Text = "Speed: " + mult.ToString("0.0") + "x";
            };
            Controls.Add(speedBar);

            CheckBox chkSendInput = new CheckBox();
            chkSendInput.Text = "Raw SendInput";
            chkSendInput.ForeColor = muted;
            chkSendInput.Location = new Point(298, 266);
            chkSendInput.AutoSize = true;
            chkSendInput.CheckedChanged += delegate(object s, EventArgs e)
            {
                Win32Input.UseSendInputMove = chkSendInput.Checked;
            };
            Controls.Add(chkSendInput);

            Panel divider = new Panel();
            divider.BackColor = Color.FromArgb(26, 30, 42);
            divider.Location = new Point(20, 310);
            divider.Size = new Size(400, 1);
            Controls.Add(divider);

            Button btnFirewall = new Button();
            btnFirewall.Text = "Fix Firewall";
            btnFirewall.FlatStyle = FlatStyle.Flat;
            btnFirewall.BackColor = Color.FromArgb(20, 28, 38);
            btnFirewall.ForeColor = accent;
            btnFirewall.FlatAppearance.BorderColor = Color.FromArgb(34, 80, 96);
            btnFirewall.Location = new Point(188, 330);
            btnFirewall.Size = new Size(112, 32);
            btnFirewall.Click += delegate(object s, EventArgs e)
            {
                try
                {
                    string exePath = Application.ExecutablePath;
                    string cmd = "/c netsh advfirewall firewall delete rule name=\"GlideDeck Host\" >nul 2>&1 & " +
                        "netsh advfirewall firewall add rule name=\"GlideDeck Host\" dir=in action=allow program=\"" + exePath + "\" enable=yes profile=any >nul 2>&1 & " +
                        "netsh advfirewall firewall add rule name=\"GlideDeck Host\" dir=in action=allow protocol=TCP localport=" + wsPort + " enable=yes profile=any >nul 2>&1 & " +
                        "netsh advfirewall firewall add rule name=\"GlideDeck Host\" dir=in action=allow protocol=UDP localport=" + udpPort + " enable=yes profile=any";
                    System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo("cmd.exe", cmd);
                    psi.Verb = "runas";
                    psi.UseShellExecute = true;
                    psi.WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden;
                    System.Diagnostics.Process p = System.Diagnostics.Process.Start(psi);
                    if (p != null) p.WaitForExit(5000);
                    HostStats.ErrorMessage = "";
                    HostStats.ConnectedDevice = "Firewall rules added! Try connecting now.";
                }
                catch (Exception ex)
                {
                    HostStats.ErrorMessage = "Firewall step cancelled: " + ex.Message;
                }
            };
            Controls.Add(btnFirewall);

            Button btnExit = new Button();
            btnExit.Text = "Quit Server";
            btnExit.FlatStyle = FlatStyle.Flat;
            btnExit.BackColor = Color.FromArgb(24, 24, 30);
            btnExit.ForeColor = Color.FromArgb(251, 113, 133);
            btnExit.FlatAppearance.BorderColor = Color.FromArgb(72, 36, 46);
            btnExit.Location = new Point(308, 330);
            btnExit.Size = new Size(112, 32);
            btnExit.Click += delegate(object s, EventArgs e)
            {
                allowExit = true;
                Close();
            };
            Controls.Add(btnExit);

            Label lblTip = new Label();
            lblTip.Text = "Close hides to tray.";
            lblTip.ForeColor = muted;
            lblTip.Font = new Font("Segoe UI", 8.5f);
            lblTip.Location = new Point(20, 338);
            lblTip.AutoSize = true;
            Controls.Add(lblTip);

            Shown += delegate(object s, EventArgs e)
            {
                txtUrl.SelectionLength = 0;
                ActiveControl = btnCopy;
            };

            ContextMenu trayMenu = new ContextMenu();
            trayMenu.MenuItems.Add("Open GlideDeck Host", delegate(object s, EventArgs e)
            {
                Show();
                WindowState = FormWindowState.Normal;
                Activate();
            });
            trayMenu.MenuItems.Add("Quit", delegate(object s, EventArgs e)
            {
                allowExit = true;
                Close();
            });

            trayIcon = new NotifyIcon();
            trayIcon.Text = "GlideDeck Host (" + lanIp + ":" + wsPort + ")";
            trayIcon.Icon = SystemIcons.Application;
            trayIcon.ContextMenu = trayMenu;
            trayIcon.Visible = true;
            trayIcon.DoubleClick += delegate(object s, EventArgs e)
            {
                Show();
                WindowState = FormWindowState.Normal;
                Activate();
            };

            uiTimer = new System.Windows.Forms.Timer();
            uiTimer.Interval = 500;
            uiTimer.Tick += delegate(object s, EventArgs e)
            {
                if (!string.IsNullOrEmpty(HostStats.ErrorMessage))
                {
                    lblStatus.Text = HostStats.ErrorMessage;
                    lblStatus.ForeColor = Color.FromArgb(251, 113, 133);
                }
                else
                {
                    lblStatus.Text = HostStats.ConnectedDevice;
                    lblStatus.ForeColor = HostStats.IsConnected ? accent : muted;
                }
                long moves;
                double maxGap;
                HostStats.SnapshotAndReset(out moves, out maxGap);
                long perSec = moves * 2;
                string gapStr = maxGap > 0.0 ? maxGap.ToString("0.0") : "--";
                lblStats.Text = "Channel: " + HostStats.LastChannel + "  ·  " + perSec + " moves/s  ·  max gap: " + gapStr + " ms";
            };
            uiTimer.Start();

            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (!allowExit && e.CloseReason == CloseReason.UserClosing)
                {
                    e.Cancel = true;
                    Hide();
                    return;
                }
                uiTimer.Stop();
                trayIcon.Visible = false;
                server.Stop();
            };
        }

        public static string GetLanIp()
        {
            try
            {
                Socket s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0);
                s.Connect("8.8.8.8", 80);
                IPEndPoint ep = s.LocalEndPoint as IPEndPoint;
                s.Close();
                if (ep != null) return ep.Address.ToString();
            }
            catch { }
            try
            {
                IPAddress[] addrs = Dns.GetHostAddresses(Dns.GetHostName());
                for (int i = 0; i < addrs.Length; i++)
                {
                    if (addrs[i].AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(addrs[i]))
                    {
                        return addrs[i].ToString();
                    }
                }
            }
            catch { }
            return "127.0.0.1";
        }

        private static void EnsureFirewallIfAdmin(int wsPort, int udpPort)
        {
            try
            {
                WindowsIdentity identity = WindowsIdentity.GetCurrent();
                if (identity == null) return;
                WindowsPrincipal principal = new WindowsPrincipal(identity);
                if (!principal.IsInRole(WindowsBuiltInRole.Administrator)) return;

                string exePath = Application.ExecutablePath;
                string cmd = "/c netsh advfirewall firewall delete rule name=\"GlideDeck Host\" >nul 2>&1 & " +
                    "netsh advfirewall firewall add rule name=\"GlideDeck Host\" dir=in action=allow program=\"" + exePath + "\" enable=yes profile=any >nul 2>&1 & " +
                    "netsh advfirewall firewall add rule name=\"GlideDeck Host\" dir=in action=allow protocol=TCP localport=" + wsPort + " enable=yes profile=any >nul 2>&1 & " +
                    "netsh advfirewall firewall add rule name=\"GlideDeck Host\" dir=in action=allow protocol=UDP localport=" + udpPort + " enable=yes profile=any";
                System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo("cmd.exe", cmd);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden;
                System.Diagnostics.Process p = System.Diagnostics.Process.Start(psi);
                if (p != null) p.WaitForExit(4000);
            }
            catch { }
        }

        public static string GetAlternateLanIps(string primary)
        {
            List<string> extras = new List<string>();
            try
            {
                IPAddress[] addrs = Dns.GetHostAddresses(Dns.GetHostName());
                for (int i = 0; i < addrs.Length; i++)
                {
                    if (addrs[i].AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(addrs[i]))
                    {
                        string ip = addrs[i].ToString();
                        if (ip != primary && !extras.Contains(ip))
                        {
                            extras.Add(ip);
                        }
                    }
                }
            }
            catch { }
            return string.Join(", ", extras.ToArray());
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            try { Win32Input.SetProcessDPIAware(); } catch { }
            try { Win32Input.SetPriorityClass(Win32Input.GetCurrentProcess(), Win32Input.HIGH_PRIORITY_CLASS); } catch { }
            try { Win32Input.timeBeginPeriod(1); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string lanIp = HostForm.GetLanIp();
            try
            {
                Application.Run(new HostForm(lanIp, "357655", 8765, 8766));
            }
            finally
            {
                try { Win32Input.timeEndPeriod(1); } catch { }
            }
        }
    }
}
