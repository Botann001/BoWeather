using System;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using BoWeather.Particles;

namespace BoWeather
{
    public class OverlayForm : Form
    {
        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll", ExactSpelling = true)]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr CreateCompatibleDC(IntPtr hDC);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll", ExactSpelling = true)]
        private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool DeleteObject(IntPtr hObject);

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public int biSize;
            public int biWidth;
            public int biHeight;
            public short biPlanes;
            public short biBitCount;
            public int biCompression;
            public int biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public int biClrUsed;
            public int biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFO
        {
            public BITMAPINFOHEADER bmiHeader;
        }

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint iUsage, out IntPtr ppvBits, IntPtr hSection, uint dwOffset);

        [DllImport("kernel32.dll", EntryPoint = "RtlZeroMemory", SetLastError = false)]
        private static extern void ZeroMemory(IntPtr dest, IntPtr size);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);
        private const uint GA_ROOT = 2;

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);
        private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(POINT Point);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        private delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);
        private LowLevelMouseProc _mouseProc;
        private IntPtr _mouseHook = IntPtr.Zero;

        [StructLayout(LayoutKind.Sequential)]
        private struct MSLLHOOKSTRUCT
        {
            public POINT pt;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public POINT pt;
        }

        [DllImport("user32.dll")]
        private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

        [DllImport("user32.dll")]
        private static extern bool PeekMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

        [DllImport("user32.dll")]
        private static extern bool TranslateMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        private static extern IntPtr DispatchMessage(ref MSG lpMsg);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool PostThreadMessage(uint idThread, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        private const uint WM_QUIT = 0x0012;

        private const int WH_MOUSE_LL = 14;
        private const int WM_MOUSEMOVE = 0x0200;
        private const int WM_LBUTTONDOWN = 0x0201;
        private const int WM_LBUTTONUP = 0x0202;
        private const int WM_RBUTTONDOWN = 0x0204;
        private const int WM_RBUTTONUP = 0x0205;
        private const int WM_MOUSEWHEEL = 0x020A;

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);
        private const int VK_LBUTTON = 0x01;

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private const int WM_HOTKEY = 0x0312;
        private const int HOTKEY_ID = 9001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;

        public TrayIconManager TrayManager { get; set; }

        private const int SM_XVIRTUALSCREEN = 76;
        private const int SM_YVIRTUALSCREEN = 77;
        private const int SM_CXVIRTUALSCREEN = 78;
        private const int SM_CYVIRTUALSCREEN = 79;

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOACTIVATE = 0x0010;

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int x; public int y; }

        [StructLayout(LayoutKind.Sequential)]
        public struct SIZE { public int cx; public int cy; }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        private const byte AC_SRC_OVER = 0;
        private const byte AC_SRC_ALPHA = 1;
        private const int ULW_ALPHA = 2;

        private const int WS_EX_LAYERED = 0x00080000;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int WS_EX_TOPMOST = 0x00000008;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_LAYERED;
                cp.ExStyle |= WS_EX_TRANSPARENT;
                cp.ExStyle |= WS_EX_TOOLWINDOW;
                cp.ExStyle |= WS_EX_NOACTIVATE;
                cp.ExStyle |= WS_EX_TOPMOST;
                return cp;
            }
        }

        private readonly System.Windows.Forms.Timer _renderTimer;
        private readonly WindowManager _windowManager;
        private readonly ParticleSystem _particleSystem;
        private readonly StringBuilder _fgClassBuffer = new StringBuilder(256);
        private readonly bool _isPrimary;
        private Screen _targetScreen;
        private readonly List<OverlayForm> _secondaryOverlays = new List<OverlayForm>();
        private OverlayForm _primaryOwner = null;     // set on secondary overlays
        private SnowmanDecorForm _snowmanPanel = null; // primary only
        private static readonly uint CurrentProcessId = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        private readonly object _overlayListLock = new object();
        private readonly object _interactionLock = new object();
        private OverlayForm _activeHookOverlay = null;
        private Thread _hookThread;
        private volatile uint _hookThreadId = 0;
        private volatile bool _hookHasActiveDrag = false;
        private ManualResetEvent _hookReady;
        private IntPtr _cachedHandle = IntPtr.Zero;
        private Rectangle _cachedBounds;
        private IntPtr _memDc = IntPtr.Zero;
        private IntPtr _dibHBitmap = IntPtr.Zero;
        private IntPtr _oldDibBitmap = IntPtr.Zero;
        private IntPtr _dibBits = IntPtr.Zero;
        private int _dibWidth = 0;
        private int _dibHeight = 0;
        private Bitmap _backBuffer;
        private Graphics _bufferGraphics;
        private volatile bool _isPaused = false;
        private bool _wasAutoPaused = false;
        private bool _autoPauseOnFullscreenGame = true;
        private volatile int _taskbarTop;
        private bool _isHookInteracting = false;
        private bool _isRightClickInteracting = false;
        private bool _isChristmasInteracting = false;
        private int _topmostCounter = 0;

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        public bool IsPrimary { get { return _isPrimary; } }
        public IList<OverlayForm> SecondaryOverlays { get { return _secondaryOverlays.AsReadOnly(); } }
        private bool IsInteracting { get { return _isHookInteracting || _isChristmasInteracting || _isRightClickInteracting || _isLeafInteracting || _isRainInteracting || _isFireflyInteracting || _isSakuraInteracting || _isCatInteracting || _isCharInteracting; } }
        private bool _isCatInteracting = false;     // the cat is held (or a click on it is in progress)
        private bool _isCharInteracting = false;    // a human character is held (or a click on it is in progress)
        private bool _isRainInteracting = false;
        private bool _rainConsumedDown = false;
        private bool _isFireflyInteracting = false;
        private bool _fireflyConsumedDown = false;
        private bool _isSakuraInteracting = false;
        private bool _sakuraConsumedDown = false;

        /// <summary>Runs an action while this overlay's interaction lock is held (UI panels changing scene state).</summary>
        public void RunLocked(Action action)
        {
            lock (_interactionLock) { action(); }
        }
        private bool _isLeafInteracting = false;
        private bool _leafConsumedDown = false;
        public ParticleSystem Particles { get { return _particleSystem; } }
        public WindowManager WindowMgr { get { return _windowManager; } }
        public ChristmasManager Christmas { get { return _particleSystem != null ? _particleSystem.Christmas : null; } }
        public bool IsPaused
        {
            get { return _isPaused; }
            set
            {
                _isPaused = value;
                if (_isPrimary)
                {
                    for (int i = 0; i < _secondaryOverlays.Count; i++)
                    {
                        _secondaryOverlays[i]._isPaused = value;
                    }
                }
            }
        }

        public bool AutoPauseOnFullscreenGame
        {
            get { return _autoPauseOnFullscreenGame; }
            set
            {
                _autoPauseOnFullscreenGame = value;
                if (!_autoPauseOnFullscreenGame && _wasAutoPaused)
                {
                    _wasAutoPaused = false;
                }
                if (_isPrimary)
                {
                    for (int i = 0; i < _secondaryOverlays.Count; i++)
                    {
                        _secondaryOverlays[i].AutoPauseOnFullscreenGame = value;
                    }
                }
            }
        }

        public OverlayForm() : this(Screen.PrimaryScreen, true)
        {
        }

        private OverlayForm(Screen targetScreen, bool isPrimary)
        {
            _isPrimary = isPrimary;
            _targetScreen = targetScreen ?? Screen.PrimaryScreen;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;

            Rectangle scrBounds = (_targetScreen != null) ? _targetScreen.Bounds : new Rectangle(0, 0, 1920, 1080);
            Bounds = scrBounds;
            _cachedBounds = scrBounds;
            _cachedHandle = this.Handle;
            int vw = scrBounds.Width;
            int vh = scrBounds.Height;

            _windowManager = new WindowManager(_cachedHandle, vw, vh, scrBounds.Left, scrBounds.Top);
            _particleSystem = new ParticleSystem(vw, vh, _isPrimary);

            _taskbarTop = GetTaskbarTop();
            _particleSystem.TaskbarTop = _taskbarTop;

            InitBuffers(vw, vh);

            if (_isPrimary)
            {
                _particleSystem.SnowplowSummoned += OnPrimarySnowplowSummoned;
                // "+ Cat" & "+ Box" in the tool panels: walk in / drop on the main monitor
                CatManager.RequestAdd = delegate
                {
                    bool added = false;
                    RunLocked(delegate { added = _particleSystem.Cat.AddCat(); });
                    return added;
                };
                CatManager.RequestAddBox = delegate
                {
                    bool added = false;
                    RunLocked(delegate { added = _particleSystem.Cat.AddBox(); });
                    return added;
                };
                // "+ Siswi" / "+ Siswa" in the tool panels: the character walks in on the main monitor
                RainManager.RequestAddCharacter = delegate(string kind)
                {
                    bool added = false;
                    RunLocked(delegate { added = _particleSystem.Rain.AddCharacter(kind); });
                    return added;
                };
                SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

                StartMouseHookThread();

                try
                {
                    RegisterHotKey(this.Handle, HOTKEY_ID, MOD_CONTROL | MOD_SHIFT, (uint)Keys.W);
                }
                catch {}

                RebuildSecondaryOverlays();

                _renderTimer = new System.Windows.Forms.Timer();
                _renderTimer.Interval = 16; // Match 60 Hz display cadence smoothly without starving message pump
                _renderTimer.Tick += OnRenderTick;
                _renderTimer.Start();
            }
        }

        private void StartMouseHookThread()
        {
            if (_hookThread != null) return;
            _hookReady = new ManualResetEvent(false);
            _hookThread = new Thread(HookThreadProc);
            _hookThread.IsBackground = true;
            _hookThread.Name = "BoWeatherMouseHookThread";
            _hookThread.Priority = ThreadPriority.AboveNormal;
            _hookThread.Start();
            _hookReady.WaitOne(300);
        }

        private void HookThreadProc()
        {
            _hookThreadId = GetCurrentThreadId();
            MSG msg;
            PeekMessage(out msg, IntPtr.Zero, 0, 0, 0);

            try
            {
                _mouseProc = MouseHookCallback;
                IntPtr hMod = GetModuleHandle(null);
                if (hMod == IntPtr.Zero) hMod = Marshal.GetHINSTANCE(typeof(OverlayForm).Module);
                _mouseHook = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, hMod, 0);
            }
            catch { }

            if (_hookReady != null)
            {
                try { _hookReady.Set(); } catch { }
            }

            while (GetMessage(out msg, IntPtr.Zero, 0, 0) > 0)
            {
                TranslateMessage(ref msg);
                DispatchMessage(ref msg);
            }

            if (_mouseHook != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_mouseHook);
                _mouseHook = IntPtr.Zero;
            }
            _hookThreadId = 0;
        }

        private void StopMouseHookThread()
        {
            if (_hookThread == null) return;
            if (_hookReady != null)
            {
                try { _hookReady.WaitOne(200); } catch { }
            }
            uint tid = _hookThreadId;
            if (tid != 0)
            {
                PostThreadMessage(tid, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
            }
            try { _hookThread.Join(300); } catch { }
            _hookThread = null;
            if (_hookReady != null)
            {
                try { _hookReady.Close(); } catch { }
                _hookReady = null;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_ID)
            {
                if (TrayManager != null)
                {
                    TrayManager.ToggleControlCenter();
                }
                return;
            }
            base.WndProc(ref m);
        }

        private void DisposeBuffers()
        {
            if (_bufferGraphics != null)
            {
                _bufferGraphics.Dispose();
                _bufferGraphics = null;
            }
            if (_backBuffer != null)
            {
                _backBuffer.Dispose();
                _backBuffer = null;
            }
            if (_memDc != IntPtr.Zero)
            {
                if (_oldDibBitmap != IntPtr.Zero)
                {
                    SelectObject(_memDc, _oldDibBitmap);
                    _oldDibBitmap = IntPtr.Zero;
                }
                DeleteDC(_memDc);
                _memDc = IntPtr.Zero;
            }
            if (_dibHBitmap != IntPtr.Zero)
            {
                DeleteObject(_dibHBitmap);
                _dibHBitmap = IntPtr.Zero;
            }
            _dibBits = IntPtr.Zero;
            _dibWidth = 0;
            _dibHeight = 0;
        }

        private void InitBuffers(int width, int height)
        {
            DisposeBuffers();

            IntPtr screenDc = GetDC(IntPtr.Zero);
            try
            {
                _memDc = CreateCompatibleDC(screenDc);
                if (_memDc != IntPtr.Zero)
                {
                    BITMAPINFO bmi = new BITMAPINFO();
                    bmi.bmiHeader.biSize = Marshal.SizeOf(typeof(BITMAPINFOHEADER));
                    bmi.bmiHeader.biWidth = width;
                    bmi.bmiHeader.biHeight = -height; // Top-down DIB
                    bmi.bmiHeader.biPlanes = 1;
                    bmi.bmiHeader.biBitCount = 32;
                    bmi.bmiHeader.biCompression = 0; // BI_RGB

                    _dibHBitmap = CreateDIBSection(_memDc, ref bmi, 0, out _dibBits, IntPtr.Zero, 0);
                    if (_dibHBitmap != IntPtr.Zero && _dibBits != IntPtr.Zero)
                    {
                        _oldDibBitmap = SelectObject(_memDc, _dibHBitmap);
                        _dibWidth = width;
                        _dibHeight = height;
                        _backBuffer = new Bitmap(width, height, width * 4, PixelFormat.Format32bppPArgb, _dibBits);
                        _bufferGraphics = Graphics.FromImage(_backBuffer);
                        return;
                    }
                }
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, screenDc);
            }

            DisposeBuffers();
            _backBuffer = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            _bufferGraphics = Graphics.FromImage(_backBuffer);
        }

        private void ClearBackBuffer()
        {
            if (_dibBits != IntPtr.Zero && _dibWidth > 0 && _dibHeight > 0)
            {
                ZeroMemory(_dibBits, (IntPtr)(_dibWidth * _dibHeight * 4));
            }
            else if (_bufferGraphics != null)
            {
                _bufferGraphics.Clear(Color.FromArgb(0, 0, 0, 0));
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Bounds.Width > 0 && Bounds.Height > 0)
            {
                lock (_overlayListLock)
                {
                    _cachedBounds = Bounds;
                }
                InitBuffers(Bounds.Width, Bounds.Height);
                if (_particleSystem != null)
                {
                    _particleSystem.SetScreenDimensions(Bounds.Width, Bounds.Height);
                }
                if (_windowManager != null)
                {
                    _windowManager.SetDimensions(Bounds.Width, Bounds.Height, Bounds.Left, Bounds.Top);
                }
            }
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                try { BeginInvoke((Action)SyncDisplayBounds); } catch { }
                return;
            }
            SyncDisplayBounds();
        }

        private void SyncDisplayBounds()
        {
            if (IsDisposed) return;
            _targetScreen = Screen.PrimaryScreen;
            Rectangle scrBounds = (_targetScreen != null) ? _targetScreen.Bounds : new Rectangle(0, 0, 1920, 1080);
            Bounds = scrBounds;
            lock (_overlayListLock)
            {
                _cachedBounds = Bounds;
            }
            _taskbarTop = GetTaskbarTop();
            if (_particleSystem != null)
            {
                _particleSystem.TaskbarTop = _taskbarTop;
            }
            if (_windowManager != null)
            {
                _windowManager.SetDimensions(scrBounds.Width, scrBounds.Height, scrBounds.Left, scrBounds.Top);
            }
            if (_isPrimary)
            {
                RebuildSecondaryOverlays();
            }
        }

        private void DisposeSecondaryOverlays()
        {
            // Pull decorations on secondary monitors back into the primary manager so they are kept
            // (and still saved) when the secondary overlays go away.
            if (_isPrimary && _particleSystem != null && _particleSystem.Christmas != null)
            {
                lock (_interactionLock)
                {
                    _particleSystem.Christmas.UnlinkAllSecondaries();
                }
            }

            List<OverlayForm> oldList;
            lock (_overlayListLock)
            {
                _activeHookOverlay = null;
                _hookHasActiveDrag = false;
                oldList = new List<OverlayForm>(_secondaryOverlays);
                _secondaryOverlays.Clear();
            }
            for (int i = 0; i < oldList.Count; i++)
            {
                OverlayForm sec = oldList[i];
                try
                {
                    if (sec != null && !sec.IsDisposed)
                    {
                        if (_particleSystem != null && _particleSystem.Rain != null && sec._particleSystem != null && sec._particleSystem.Rain != null)
                        {
                            lock (_interactionLock)
                            {
                                lock (sec._interactionLock)
                                {
                                    sec._particleSystem.Rain.TransferAllCharactersTo(_particleSystem.Rain);
                                }
                            }
                        }
                        sec.Close();
                        sec.Dispose();
                    }
                }
                catch { }
            }
        }

        private void RebuildSecondaryOverlays()
        {
            if (!_isPrimary || IsDisposed) return;

            DisposeSecondaryOverlays();

            Screen primary = Screen.PrimaryScreen;
            Screen[] allScreens = Screen.AllScreens;
            List<OverlayForm> created = new List<OverlayForm>();
            for (int i = 0; i < allScreens.Length; i++)
            {
                Screen scr = allScreens[i];
                if (scr == null) continue;
                if (scr.Primary || (primary != null && scr.Bounds == primary.Bounds)) continue;

                OverlayForm sec = new OverlayForm(scr, false);
                sec._primaryOwner = this;
                SyncSettingsTo(sec);
                created.Add(sec);
                sec.Show();
                sec.RenderFrame();
            }

            lock (_overlayListLock)
            {
                _secondaryOverlays.AddRange(created);
            }

            // Link each monitor's decorations to the primary and move saved items onto the monitor they belong to
            ChristmasManager primaryMgr = _particleSystem != null ? _particleSystem.Christmas : null;
            if (primaryMgr != null)
            {
                lock (_interactionLock)
                {
                    primaryMgr.ScreenBounds = _cachedBounds;
                    for (int i = 0; i < created.Count; i++)
                    {
                        ChristmasManager secMgr = created[i].Christmas;
                        if (secMgr != null) primaryMgr.LinkSecondary(secMgr, created[i]._cachedBounds);
                    }
                    primaryMgr.RedistributeToSecondaries();
                }
            }
        }

        private void SyncSettingsTo(OverlayForm sec)
        {
            if (sec == null || sec.IsDisposed || _particleSystem == null || sec._particleSystem == null) return;

            sec._isPaused = _isPaused;
            sec._autoPauseOnFullscreenGame = _autoPauseOnFullscreenGame;

            ParticleSystem dst = sec._particleSystem;
            if (dst.CurrentEffect != _particleSystem.CurrentEffect)
            {
                dst.SwitchEffect(_particleSystem.CurrentEffect);
            }
            if (dst.Density != _particleSystem.Density)
            {
                dst.Density = _particleSystem.Density;
            }
            dst.Wind = _particleSystem.Wind;
            dst.Direction = _particleSystem.Direction;
            dst.EnableWindowPhysics = _particleSystem.EnableWindowPhysics;
            if (dst.Snowplow != null && _particleSystem.Snowplow != null)
            {
                dst.Snowplow.AutoPatrolEnabled = _particleSystem.Snowplow.AutoPatrolEnabled;
            }
        }

        private void OnPrimarySnowplowSummoned()
        {
            for (int i = 0; i < _secondaryOverlays.Count; i++)
            {
                OverlayForm sec = _secondaryOverlays[i];
                if (sec != null && !sec.IsDisposed && sec._particleSystem != null)
                {
                    sec._particleSystem.SummonSnowplowLocal();
                }
            }
        }

        private void OnRenderTick(object sender, EventArgs e)
        {
            try
            {
                UpdateLeafToolbar();

                if (_isPaused) return;

                // Auto-pause per monitor: only the monitor showing a fullscreen game / video goes quiet
                List<OverlayForm> overlays = AllOverlays();
                bool[] fullscreen = DetectFullscreenMonitors(overlays);

                for (int i = 0; i < overlays.Count; i++)
                {
                    OverlayForm o = overlays[i];
                    if (o.IsDisposed) continue;
                    if (o != this) SyncSettingsTo(o);

                    if (fullscreen[i])
                    {
                        if (!o._wasAutoPaused)
                        {
                            o._wasAutoPaused = true;
                            o.ClearAndRenderEmpty();
                        }
                        continue; // 0% CPU, 0% GPU on that monitor while the game / film plays
                    }
                    o._wasAutoPaused = false;
                    o.RenderFrame();
                }

                // The floating Control Center pill hides while its own monitor is fullscreen
                UpdateWidgetForFullscreen(overlays, fullscreen);
            }
            catch { }
        }

        private bool[] _fullscreenCache = new bool[0];
        private int _fullscreenScanCounter = 0;
        private bool _widgetHiddenForFullscreen = false;

        /// <summary>For each overlay (same order as AllOverlays), whether its monitor shows a fullscreen window.
        /// Rescanned about 6 times a second; all false when auto-pause is turned off.</summary>
        private bool[] DetectFullscreenMonitors(List<OverlayForm> overlays)
        {
            if (!_autoPauseOnFullscreenGame) return new bool[overlays.Count];
            if (_fullscreenCache.Length != overlays.Count || ++_fullscreenScanCounter >= 10)
            {
                _fullscreenScanCounter = 0;
                Rectangle[] monitors = new Rectangle[overlays.Count];
                for (int i = 0; i < overlays.Count; i++) monitors[i] = overlays[i]._cachedBounds;
                try { _fullscreenCache = FullscreenDetector.Scan(monitors); }
                catch { _fullscreenCache = new bool[overlays.Count]; }
            }
            return _fullscreenCache;
        }

        private void UpdateWidgetForFullscreen(List<OverlayForm> overlays, bool[] fullscreen)
        {
            if (TrayManager == null) return;
            bool hide = false;
            FloatingWidgetForm widget = TrayManager.WidgetForm;
            Point probe = (widget != null && !widget.IsDisposed)
                ? new Point(widget.Left + widget.Width / 2, widget.Top + widget.Height / 2)
                : new Point(_cachedBounds.Left + 10, _cachedBounds.Top + 10);
            for (int i = 0; i < overlays.Count; i++)
            {
                Rectangle ob = overlays[i]._cachedBounds;
                if (fullscreen[i] && ob.Contains(probe)) hide = true;
            }
            if (hide != _widgetHiddenForFullscreen)
            {
                _widgetHiddenForFullscreen = hide;
                TrayManager.OnFullscreenStateChanged(hide);
            }
        }

        internal void ClearAndRenderEmpty()
        {
            if (IsDisposed || _bufferGraphics == null) return;
            ClearBackBuffer();
            RenderLayeredWindow();
        }

        internal void RenderFrame()
        {
            if (IsDisposed || _bufferGraphics == null) return;

            _topmostCounter++;
            if (_topmostCounter >= 60)
            {
                _topmostCounter = 0;
                SetWindowPos(this.Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            }

            _taskbarTop = GetTaskbarTop();
            _particleSystem.TaskbarTop = _taskbarTop;

            _windowManager.RefreshWindows(false);

            Point cursor = Cursor.Position;
            bool cursorOnMonitor = Bounds.Contains(cursor);
            int mouseX = cursorOnMonitor ? (cursor.X - Bounds.Left) : -9999;
            int mouseY = cursorOnMonitor ? (cursor.Y - Bounds.Top) : -9999;
            bool isMouseDown = cursorOnMonitor && _isPrimary && (_mouseHook == IntPtr.Zero) && ((GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0);

            lock (_interactionLock)
            {
                if (_particleSystem.Christmas != null)
                {
                    _particleSystem.Christmas.UpdateHover(mouseX, mouseY);
                }

                // Safety net: if a mouse-up was missed, never leave the rake/shovel/blower stuck on
                if (!_isLeafInteracting && _particleSystem.Leaves.IsToolActive)
                {
                    _particleSystem.Leaves.CancelTool();
                }
                if (!_isRainInteracting && _particleSystem.Rain.IsToolActive)
                {
                    _particleSystem.Rain.CancelTool();
                }
                if (!_isCatInteracting && _particleSystem.Cat.IsDragging)
                {
                    _particleSystem.Cat.CancelDrag();
                }
                if (!_isFireflyInteracting && _particleSystem.FireflyJars.IsToolActive)
                {
                    _particleSystem.FireflyJars.CancelTool();
                }
                if (!_isCharInteracting && _particleSystem.Rain.IsCharacterInteracting)
                {
                    _particleSystem.Rain.CancelCharacterInteract();
                }

                _particleSystem.Update(_windowManager, mouseX, mouseY, isMouseDown);

                ClearBackBuffer();

                _particleSystem.Draw(_bufferGraphics, _windowManager);
            }

            RenderLayeredWindow();
        }

        private static bool IsDesktopWindow(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return false;
            StringBuilder sb = new StringBuilder(64);
            GetClassName(hWnd, sb, 64);
            string cls = sb.ToString();
            return (cls == "Progman" || cls == "WorkerW" || cls == "SHELLDLL_DefView" || cls == "SysListView32");
        }

        private static bool IsDesktopOrTaskbarWindow(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return false;
            StringBuilder sb = new StringBuilder(64);
            GetClassName(hWnd, sb, 64);
            string cls = sb.ToString();
            return (cls == "Progman" || cls == "WorkerW" || cls == "SHELLDLL_DefView" || cls == "SysListView32" ||
                    cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd" || cls.Contains("Tray") || cls.Contains("Taskbar"));
        }

        private int GetTaskbarTop()
        {
            if (_isPrimary)
            {
                IntPtr hTaskbar = FindWindow("Shell_TrayWnd", null);
                if (hTaskbar != IntPtr.Zero)
                {
                    RECT tbRect;
                    if (GetWindowRect(hTaskbar, out tbRect))
                    {
                        int localTop = tbRect.Top - Bounds.Top;
                        if (localTop > 100 && localTop < Bounds.Height)
                        {
                            return localTop;
                        }
                    }
                }
            }

            Screen scr = _targetScreen ?? Screen.FromHandle(this.Handle);
            if (scr != null)
            {
                int waBottom = scr.WorkingArea.Bottom - Bounds.Top;
                if (waBottom > 100 && waBottom <= Bounds.Height)
                {
                    return waBottom;
                }
            }

            return Bounds.Height - 48;
        }

        private bool IsPointOnSnowSurface(int x, int y, Rectangle bounds)
        {
            if (_windowManager != null)
            {
                List<WindowInfo> windows = _windowManager.ActiveWindows;
                for (int w = 0; w < windows.Count; w++)
                {
                    WindowInfo win = windows[w];
                    if (win.SnowHeights == null || !win.HasSnow()) continue;
                    Rectangle b = win.Bounds;
                    if (x >= b.Left && x <= b.Right && y >= b.Top - 35 && y <= b.Top + 6)
                    {
                        return true;
                    }
                }

                if (_windowManager.FloorSnowPoints != null)
                {
                    int tbTop = _taskbarTop;
                    int floorLevel = (tbTop > 100 && tbTop <= bounds.Height) ? tbTop : bounds.Height;
                    if (y >= floorLevel - 110 && y <= bounds.Height + 15)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private OverlayForm FindOverlayAt(int screenX, int screenY)
        {
            lock (_overlayListLock)
            {
                if (_cachedBounds.Contains(screenX, screenY)) return this;
                for (int i = 0; i < _secondaryOverlays.Count; i++)
                {
                    OverlayForm sec = _secondaryOverlays[i];
                    if (sec != null && !sec.IsDisposed)
                    {
                        Rectangle secBounds = sec._cachedBounds;
                        if (secBounds.Contains(screenX, screenY))
                        {
                            return sec;
                        }
                    }
                }
            }
            return null;
        }

        private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (nCode >= 0 && !_isPaused && _particleSystem != null &&
                    (_particleSystem.CurrentEffect == EffectType.Snow || _particleSystem.CurrentEffect == EffectType.AutumnLeaves ||
                     _particleSystem.CurrentEffect == EffectType.Rain || _particleSystem.CurrentEffect == EffectType.Fireflies ||
                     _particleSystem.CurrentEffect == EffectType.Sakura ||
                     CatManager.TotalCats > 0 || CatManager.TotalBoxes > 0 || RainManager.TotalCharacters > 0))  // cat, box & human characters work in every weather, Sakura too
                {
                    int msg = wParam.ToInt32();

                    // Zero-latency fast-path: normal cursor movement when no drag is active returns immediately!
                    if (msg == WM_MOUSEMOVE && !_hookHasActiveDrag)
                    {
                        return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
                    }

                    MSLLHOOKSTRUCT hook = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(MSLLHOOKSTRUCT));

                    OverlayForm target;
                    lock (_overlayListLock)
                    {
                        target = (_activeHookOverlay != null && _activeHookOverlay.IsInteracting && !_activeHookOverlay.IsDisposed)
                            ? _activeHookOverlay
                            : null;
                    }
                    if (target == null)
                    {
                        target = FindOverlayAt(hook.pt.x, hook.pt.y);
                    }

                    if (target == null)
                    {
                        return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
                    }

                    // A monitor paused for a fullscreen game / film: clicks go straight to it, never to hidden snow
                    if (target._wasAutoPaused && !target.IsInteracting)
                    {
                        return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
                    }

                    // Each monitor has its own overlay and SnowballManager. When a dragged snowball/snowman
                    // is carried onto another monitor, hand it over so that monitor draws and owns it.
                    if (msg == WM_MOUSEMOVE && (target._isHookInteracting || target._isChristmasInteracting || target._isRainInteracting || target._isFireflyInteracting || target._isSakuraInteracting || target._isCatInteracting || target._isCharInteracting))
                    {
                        OverlayForm dest = FindOverlayAt(hook.pt.x, hook.pt.y);
                        if (dest != null && dest != target && !dest.IsDisposed && TryTransferDrag(target, dest, hook.pt))
                        {
                            target = dest;
                            lock (_overlayListLock)
                            {
                                _activeHookOverlay = dest;
                            }
                        }
                    }

                    // Clicks on our own panels (e.g. the snowman panel) belong to that panel, not to snow behind it
                    if ((msg == WM_LBUTTONDOWN || msg == WM_RBUTTONDOWN || msg == WM_MOUSEWHEEL) && !target.IsInteracting && IsOwnUiWindowAt(hook.pt))
                    {
                        return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
                    }

                    int waitMs = (msg == WM_LBUTTONUP || msg == WM_RBUTTONUP) ? 25 : 10;
                    bool entered = Monitor.TryEnter(target._interactionLock, waitMs);
                    if (!entered)
                    {
                        if (msg == WM_LBUTTONUP || msg == WM_RBUTTONUP)
                        {
                            target._isHookInteracting = false;
                            target._isChristmasInteracting = false;
                            target._isRightClickInteracting = false;
                            target._isLeafInteracting = false;
                            target._isRainInteracting = false;
                            target._isFireflyInteracting = false;
                            target._isSakuraInteracting = false;
                            target._isCatInteracting = false;
                            target._isCharInteracting = false;
                            target._charRightDown = false;
                            _activeHookOverlay = null;
                            _hookHasActiveDrag = false;
                        }
                        return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
                    }

                    bool consume = false;
                    try
                    {
                        consume = target.ProcessHookMouseEvent(msg, hook);
                    }
                    finally
                    {
                        Monitor.Exit(target._interactionLock);
                    }

                    bool interacting = target.IsInteracting;
                    _hookHasActiveDrag = interacting;
                    lock (_overlayListLock)
                    {
                        if (interacting)
                        {
                            _activeHookOverlay = target;
                        }
                        else if (_activeHookOverlay == target)
                        {
                            _activeHookOverlay = null;
                        }
                    }

                    if (consume)
                    {
                        return (IntPtr)1;
                    }
                }
            }
            catch { }

            return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        /// <summary>
        /// Moves the snowball or Christmas decoration being dragged on <paramref name="src"/> into
        /// <paramref name="dst"/>'s managers and continues the drag there. Returns false (no change) if
        /// either overlay is busy or nothing transferable is being dragged.
        /// </summary>
        private static bool TryTransferDrag(OverlayForm src, OverlayForm dst, POINT pt)
        {
            if (src._particleSystem == null || dst._particleSystem == null) return false;

            bool srcEntered = false;
            bool dstEntered = false;
            try
            {
                srcEntered = Monitor.TryEnter(src._interactionLock, 10);
                if (!srcEntered) return false;
                dstEntered = Monitor.TryEnter(dst._interactionLock, 10);
                if (!dstEntered) return false;

                if (dst.IsInteracting) return false;
                if (dst._wasAutoPaused) return false;   // don't drop things onto a monitor hidden behind a fullscreen film

                Rectangle db = dst._cachedBounds;
                float dstX = pt.x - db.Left;
                float dstY = pt.y - db.Top;

                if (src._isHookInteracting && src._particleSystem.Snowballs.DraggedBall != null)
                {
                    Snowball ball = src._particleSystem.Snowballs.DetachDraggedBall();
                    src._isHookInteracting = false;
                    dst._particleSystem.Snowballs.AdoptDraggedBall(ball, dstX, dstY);
                    dst._isHookInteracting = true;
                    return true;
                }

                RainManager srcChar = src._particleSystem.Rain;
                RainManager dstChar = dst._particleSystem.Rain;
                if (src._isCharInteracting && srcChar != null && dstChar != null && srcChar.HasTransferableCharacterDrag && srcChar.TransferCharacterDragTo(dstChar, dstX, dstY))
                {
                    src._isCharInteracting = false;
                    dst._isCharInteracting = true;
                    return true;
                }

                FireflyJarManager srcJars = src._particleSystem.FireflyJars;
                FireflyJarManager dstJars = dst._particleSystem.FireflyJars;
                if (src._isFireflyInteracting && srcJars != null && dstJars != null && srcJars.HasTransferableDrag &&
                    srcJars.TransferDragTo(dstJars, dstX, dstY))
                {
                    src._isFireflyInteracting = false;
                    src._fireflyConsumedDown = false;
                    dst._isFireflyInteracting = true;
                    dst._fireflyConsumedDown = true;
                    return true;
                }

                RainManager srcRain = src._particleSystem.Rain;
                RainManager dstRain = dst._particleSystem.Rain;
                if (src._isRainInteracting && srcRain != null && dstRain != null && srcRain.HasTransferableDrag &&
                    srcRain.TransferDragTo(dstRain, dstX, dstY))
                {
                    src._isRainInteracting = false;
                    src._rainConsumedDown = false;
                    dst._isRainInteracting = true;
                    dst._rainConsumedDown = true;
                    return true;
                }

                CatManager srcCat = src._particleSystem.Cat;
                CatManager dstCat = dst._particleSystem.Cat;
                if (src._isCatInteracting && srcCat.HasTransferableDrag && srcCat.TransferDragTo(dstCat, dstX, dstY))
                {
                    src._isCatInteracting = false;
                    dst._isCatInteracting = true;
                    return true;
                }

                ChristmasManager srcXmas = src._particleSystem.Christmas;
                ChristmasManager dstXmas = dst._particleSystem.Christmas;
                if (src._isChristmasInteracting && srcXmas != null && dstXmas != null &&
                    srcXmas.TransferGrabbedItemTo(dstXmas, dstX, dstY))
                {
                    src._isChristmasInteracting = false;
                    dst._isChristmasInteracting = true;
                    return true;
                }
                return false;
            }
            finally
            {
                if (dstEntered) Monitor.Exit(dst._interactionLock);
                if (srcEntered) Monitor.Exit(src._interactionLock);
            }
        }

        // ------------------------------------------------------------------
        // Snowman dress-up panel (primary overlay only; runs on the UI thread)
        // ------------------------------------------------------------------

        private List<OverlayForm> AllOverlays()
        {
            List<OverlayForm> all = new List<OverlayForm>();
            all.Add(this);
            lock (_overlayListLock)
            {
                for (int i = 0; i < _secondaryOverlays.Count; i++)
                {
                    if (_secondaryOverlays[i] != null && !_secondaryOverlays[i].IsDisposed) all.Add(_secondaryOverlays[i]);
                }
            }
            return all;
        }

        private OverlayForm FindSnowballOwner(Snowball b)
        {
            foreach (OverlayForm o in AllOverlays())
            {
                if (o._particleSystem == null) continue;
                lock (o._interactionLock)
                {
                    if (o._particleSystem.Snowballs.Contains(b)) return o;
                }
            }
            return null;
        }

        private void ShatterSnowballAnywhere(Snowball b)
        {
            OverlayForm owner = FindSnowballOwner(b);
            if (owner == null) return;
            lock (owner._interactionLock)
            {
                owner._particleSystem.Snowballs.ShatterBall(b, owner._particleSystem.SpawnSnowPuff);
            }
        }

        private CharacterLookForm _characterPanel = null; // primary only

        /// <summary>Called from the mouse hook: opens the outfit panel on the UI thread.</summary>
        private void OpenCharacterPanel(RainCharacter c)
        {
            OverlayForm primary = _primaryOwner ?? this;
            try { primary.BeginInvoke((MethodInvoker)delegate { primary.ShowCharacterPanel(c); }); } catch { }
        }

        /// <summary>The overlay and manager a character is in now, or null.</summary>
        private OverlayForm FindCharacterOwner(RainCharacter c, out RainManager manager)
        {
            manager = null;
            foreach (OverlayForm o in AllOverlays())
            {
                if (o._particleSystem == null) continue;
                RainManager m = o._particleSystem.Rain;
                if (m == null) continue;
                lock (o._interactionLock)      // the mouse hook moves characters between monitors under this lock
                {
                    foreach (RainCharacter rc in m.Characters) if (rc == c) { manager = m; return o; }
                }
            }
            return null;
        }

        private void SendCharacterHomeAnywhere(RainCharacter c)
        {
            RainManager m;
            OverlayForm owner = FindCharacterOwner(c, out m);
            if (owner == null || m == null) return;
            lock (owner._interactionLock) m.SendHome(c);
        }

        /// <summary>The character's outfit was changed in the panel: swap its pictures (under its overlay's lock).</summary>
        private void ApplyCharacterOutfit(RainCharacter c)
        {
            CharacterSpriteSet s = CharacterSprites.ForLook(c.Kind, c.Look, c.NightMode);
            if (s == null) return;
            RainManager m;
            OverlayForm owner = FindCharacterOwner(c, out m);
            if (owner == null) { c.Sprites = s; return; }
            lock (owner._interactionLock) c.Sprites = s;
        }

        internal void ShowCharacterPanel(RainCharacter c)
        {
            if (!_isPrimary || IsDisposed || c == null || c.Leaving) return;
            if (_characterPanel != null && !_characterPanel.IsDisposed)
            {
                if (_characterPanel.Character == c) { _characterPanel.Activate(); return; }
                _characterPanel.Close();
            }
            RainManager mgr;
            OverlayForm owner;
            owner = FindCharacterOwner(c, out mgr);
            if (owner == null) return;

            bool dark = TrayManager != null ? TrayManager.IsDarkMode : true;
            bool isId = TrayManager == null || TrayManager.CurrentLanguage == AppLanguage.Indonesian;
            CharacterLookForm panel = new CharacterLookForm(c,
                delegate(RainCharacter rc) { RainManager m; return FindCharacterOwner(rc, out m) != null; },
                SendCharacterHomeAnywhere, dark, isId, ApplyCharacterOutfit);

            // Beside the character, inside that monitor's working area
            Rectangle ob = owner._cachedBounds;
            int cx = (int)(ob.Left + c.X), cy = (int)(ob.Top + c.Y);
            Rectangle wa = Screen.FromRectangle(ob).WorkingArea;
            int x = cx + 50;
            if (x + panel.Width > wa.Right) x = cx - 50 - panel.Width;
            if (x < wa.Left) x = wa.Left + 12;
            int y = cy - 80 - panel.Height / 2;
            y = Math.Max(wa.Top + 12, Math.Min(wa.Bottom - panel.Height - 12, y));
            panel.Location = new Point(x, y);

            panel.FormClosed += delegate { if (_characterPanel == panel) _characterPanel = null; };
            _characterPanel = panel;
            panel.Show();
            panel.Activate();
        }

        internal void ShowSnowmanPanel(Snowball snowman)
        {
            if (!_isPrimary || IsDisposed || snowman == null) return;

            if (_snowmanPanel != null && !_snowmanPanel.IsDisposed)
            {
                if (_snowmanPanel.Ball == snowman) { _snowmanPanel.Activate(); return; }
                _snowmanPanel.Close();
            }

            OverlayForm owner = FindSnowballOwner(snowman);
            if (owner == null) return;

            bool dark = TrayManager != null ? TrayManager.IsDarkMode : true;
            bool isId = TrayManager == null || TrayManager.CurrentLanguage == AppLanguage.Indonesian;
            SnowmanDecorForm panel = new SnowmanDecorForm(snowman,
                delegate(Snowball b) { return FindSnowballOwner(b) != null; },
                ShatterSnowballAnywhere, dark, isId);

            // Place the panel beside the snowman, inside that monitor's working area
            RectangleF sb = snowman.GetBounds();
            Rectangle ob = owner._cachedBounds;
            Rectangle snowScreen = new Rectangle((int)(ob.Left + sb.Left), (int)(ob.Top + sb.Top), (int)sb.Width, (int)sb.Height);
            Rectangle wa = Screen.FromRectangle(ob).WorkingArea;
            int x = snowScreen.Right + 24;
            if (x + panel.Width > wa.Right) x = snowScreen.Left - 24 - panel.Width;
            if (x < wa.Left) x = wa.Left + 12;
            int y = snowScreen.Top + snowScreen.Height / 2 - panel.Height / 2;
            y = Math.Max(wa.Top + 12, Math.Min(wa.Bottom - panel.Height - 12, y));
            panel.Location = new Point(x, y);

            panel.FormClosed += delegate { if (_snowmanPanel == panel) _snowmanPanel = null; };
            _snowmanPanel = panel;
            panel.Show();
            panel.Activate();
        }

        /// <summary>
        /// True if the point is over one of this app's own windows (panels, widget, control center),
        /// so mouse clicks there must not grab, shatter or roll snowballs behind it.
        /// </summary>
        private bool IsOwnUiWindowAt(POINT pt)
        {
            IntPtr w = WindowFromPoint(pt);
            if (w == IntPtr.Zero) return false;
            IntPtr root = GetAncestor(w, GA_ROOT);
            if (root == IntPtr.Zero) root = w;
            uint pid;
            GetWindowThreadProcessId(root, out pid);
            if (pid != CurrentProcessId) return false;

            if (root == _cachedHandle) return false;
            lock (_overlayListLock)
            {
                for (int i = 0; i < _secondaryOverlays.Count; i++)
                {
                    if (_secondaryOverlays[i] != null && root == _secondaryOverlays[i]._cachedHandle) return false;
                }
            }
            return true;
        }

        /// <summary>Autumn mode: rake / shovel / blower with the left button, right-click bursts a leaf pile.</summary>
        private bool ProcessLeafHookEvent(int msg, MSLLHOOKSTRUCT hook, int mouseX, int mouseY)
        {
            LeafManager leaves = _particleSystem.Leaves;
            if (leaves == null) return false;

            if (msg == WM_LBUTTONDOWN)
            {
                LeafTool tool = LeafTools.Current;
                if (tool == LeafTool.Hand) return false;

                IntPtr wnd = WindowFromPoint(hook.pt);
                LeafPile pileHit = leaves.HitPile(mouseX, mouseY);
                // Blower and shovel also work on leaves lying on top of a window (titlebar / tabs)
                bool onWindowLeaves = (tool == LeafTool.Blower || tool == LeafTool.Shovel) && leaves.HasWindowLeavesNear(mouseX, mouseY);
                // Only start on the desktop / taskbar, on a leaf pile, or on leaves on a window ledge
                if (!IsDesktopOrTaskbarWindow(wnd) && pileHit == null && !onWindowLeaves) return false;

                if (leaves.BeginTool(tool, mouseX, mouseY, _windowManager))
                {
                    _isLeafInteracting = true;
                    // Swallow the click so it doesn't select a tab or drag the window underneath
                    _leafConsumedDown = IsDesktopWindow(wnd) || pileHit != null || onWindowLeaves;
                    return _leafConsumedDown;
                }
                return false;
            }
            else if (msg == WM_MOUSEMOVE)
            {
                if (_isLeafInteracting) leaves.MoveTool(mouseX, mouseY, _windowManager);
            }
            else if (msg == WM_LBUTTONUP)
            {
                if (_isLeafInteracting)
                {
                    _isLeafInteracting = false;
                    leaves.EndTool(mouseX, mouseY, _windowManager);
                    bool consume = _leafConsumedDown;
                    _leafConsumedDown = false;
                    return consume;
                }
            }
            else if (msg == WM_RBUTTONDOWN)
            {
                LeafPile pile = leaves.HitPile(mouseX, mouseY);
                if (pile != null)
                {
                    _isRightClickInteracting = true;
                    leaves.Burst(pile);
                    return true; // no desktop context menu
                }
            }
            else if (msg == WM_RBUTTONUP)
            {
                if (_isRightClickInteracting)
                {
                    _isRightClickInteracting = false;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Sakura mode: drag tree/mat/lantern with Hand, wave Sensu fan with left-click, right-click tree to shake petals.</summary>
        private bool ProcessSakuraHookEvent(int msg, MSLLHOOKSTRUCT hook, int mouseX, int mouseY)
        {
            SakuraManager sakura = _particleSystem.Sakura;
            if (sakura == null) return false;

            if (msg == WM_LBUTTONDOWN)
            {
                SakuraTool tool = SakuraTools.Current;
                IntPtr wnd = WindowFromPoint(hook.pt);
                if (tool == SakuraTool.Hand)
                {
                    if (sakura.HitLantern(mouseX, mouseY) == null && sakura.HitMat(mouseX, mouseY) == null && sakura.HitTree(mouseX, mouseY) == null)
                        return false;
                    if (sakura.BeginTool(tool, mouseX, mouseY, _windowManager))
                    {
                        _isSakuraInteracting = true;
                        _sakuraConsumedDown = true;
                        return true;
                    }
                    return false;
                }

                bool onWindowPetals = sakura.HasWindowPetalsNear(mouseX, mouseY);
                if (!IsDesktopOrTaskbarWindow(wnd) && !onWindowPetals) return false;
                if (sakura.BeginTool(tool, mouseX, mouseY, _windowManager))
                {
                    _isSakuraInteracting = true;
                    _sakuraConsumedDown = IsDesktopWindow(wnd) || onWindowPetals;
                    return _sakuraConsumedDown;
                }
                return false;
            }
            else if (msg == WM_MOUSEMOVE)
            {
                if (_isSakuraInteracting) sakura.MoveTool(mouseX, mouseY, _windowManager);
            }
            else if (msg == WM_LBUTTONUP)
            {
                if (_isSakuraInteracting)
                {
                    _isSakuraInteracting = false;
                    sakura.EndTool(mouseX, mouseY, _windowManager);
                    bool consume = _sakuraConsumedDown;
                    _sakuraConsumedDown = false;
                    return consume;
                }
            }
            else if (msg == WM_RBUTTONDOWN)
            {
                SakuraTree t = sakura.HitTree(mouseX, mouseY);
                if (t != null)
                {
                    _isRightClickInteracting = true;
                    sakura.ShakeOrRemoveTree(t);
                    return true;
                }
                HanamiMat m = sakura.HitMat(mouseX, mouseY);
                if (m != null)
                {
                    _isRightClickInteracting = true;
                    sakura.RemoveMat(m);
                    return true;
                }
                SakuraLantern l = sakura.HitLantern(mouseX, mouseY);
                if (l != null)
                {
                    _isRightClickInteracting = true;
                    sakura.RemoveLantern(l);
                    return true;
                }
            }
            else if (msg == WM_RBUTTONUP)
            {
                if (_isRightClickInteracting)
                {
                    _isRightClickInteracting = false;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Season tools (picked in the Control Center) only exist in their season: go back to the hand otherwise.</summary>
        private void UpdateLeafToolbar()
        {
            if (!_isPrimary || _particleSystem == null) return;
            if (_particleSystem.CurrentEffect != EffectType.AutumnLeaves && LeafTools.Current != LeafTool.Hand)
            {
                LeafTools.Current = LeafTool.Hand;
            }
            if (_particleSystem.CurrentEffect != EffectType.Rain && RainTools.Current != RainTool.Hand)
            {
                RainTools.Current = RainTool.Hand;
            }
            if (_particleSystem.CurrentEffect != EffectType.Fireflies && FireflyTools.Current != FireflyTool.Hand)
            {
                FireflyTools.Current = FireflyTool.Hand;
            }
            if (_particleSystem.CurrentEffect != EffectType.Sakura && SakuraTools.Current != SakuraTool.Hand)
            {
                SakuraTools.Current = SakuraTool.Hand;
            }
        }

        /// <summary>
        /// Rain mode. Hand: drag a standing bucket. Bucket: hold to pour. Mop: hold and drag over puddles.
        /// Right-click a standing bucket: pour it out, or remove it when empty.
        /// </summary>
        /// <summary>
        /// Firefly season. Hand: drag a standing jar, click a firefly to make it flash and flee.
        /// Jar / Net: hold and sweep to catch, right-click to put the jar down / let the netted ones go;
        /// with the net, click a standing jar to empty the net into it. Right-click a standing jar: open / remove.
        /// </summary>
        private bool ProcessFireflyHookEvent(int msg, MSLLHOOKSTRUCT hook, int mouseX, int mouseY)
        {
            FireflyJarManager jars = _particleSystem.FireflyJars;
            if (jars == null) return false;

            if (msg == WM_LBUTTONDOWN)
            {
                FireflyTool tool = FireflyTools.Current;
                IntPtr wnd = WindowFromPoint(hook.pt);
                FireflyJar jarHit = jars.HitJar(mouseX, mouseY);

                if (tool == FireflyTool.Hand)
                {
                    if (jarHit == null)
                    {
                        // Only the desktop: never steal clicks from apps
                        if (IsDesktopOrTaskbarWindow(wnd) && _particleSystem.StartleFireflyAt(mouseX, mouseY))
                        {
                            _isRightClickInteracting = false;
                            _fireflyConsumedDown = true;
                            _isFireflyInteracting = true;
                            return true;
                        }
                        return false;
                    }
                }
                else if (jarHit == null && !IsDesktopOrTaskbarWindow(wnd))
                {
                    return false;   // catching starts on the desktop; you can sweep anywhere afterwards
                }

                if (jars.BeginTool(tool, mouseX, mouseY, _windowManager))
                {
                    _isFireflyInteracting = true;
                    _fireflyConsumedDown = true;
                    return true;
                }
                return false;
            }
            else if (msg == WM_MOUSEMOVE)
            {
                if (_isFireflyInteracting)
                {
                    jars.MoveTool(mouseX, mouseY, _windowManager);
                }
            }
            else if (msg == WM_LBUTTONUP)
            {
                if (_isFireflyInteracting)
                {
                    _isFireflyInteracting = false;
                    jars.EndTool(mouseX, mouseY, _windowManager);
                    bool consume = _fireflyConsumedDown;
                    _fireflyConsumedDown = false;
                    return consume;
                }
            }
            else if (msg == WM_RBUTTONDOWN)
            {
                FireflyJar j = jars.HitJar(mouseX, mouseY);
                if (j != null)
                {
                    _isRightClickInteracting = true;
                    jars.OpenOrRemoveJar(j);
                    return true;
                }
                FireflyTool tool = FireflyTools.Current;
                if (tool != FireflyTool.Hand && IsDesktopOrTaskbarWindow(WindowFromPoint(hook.pt)) && jars.RightClickTool(tool, mouseX, mouseY))
                {
                    _isRightClickInteracting = true;
                    return true;
                }
            }
            else if (msg == WM_RBUTTONUP)
            {
                if (_isRightClickInteracting)
                {
                    _isRightClickInteracting = false;
                    return true;
                }
            }
            return false;
        }

        private bool ProcessRainHookEvent(int msg, MSLLHOOKSTRUCT hook, int mouseX, int mouseY)
        {
            RainManager rain = _particleSystem.Rain;
            if (rain == null) return false;

            if (msg == WM_LBUTTONDOWN)
            {
                RainTool tool = RainTools.Current;
                IntPtr wnd = WindowFromPoint(hook.pt);
                PlacedBucket bucketHit = rain.HitBucket(mouseX, mouseY);

                BusStop stopHit = (tool == RainTool.Hand && bucketHit == null) ? rain.HitBusStop(mouseX, mouseY) : null;
                if (tool == RainTool.Hand && bucketHit == null && stopHit == null) return false;
                if (tool == RainTool.Umbrella) return false;
                // Pouring and mopping start on the desktop / taskbar; a standing bucket can be grabbed anywhere
                if (tool != RainTool.Hand && !IsDesktopOrTaskbarWindow(wnd)) return false;

                if (rain.BeginTool(tool, mouseX, mouseY, _windowManager))
                {
                    _isRainInteracting = true;
                    _rainConsumedDown = IsDesktopWindow(wnd) || bucketHit != null || stopHit != null;
                    return _rainConsumedDown;
                }
                return false;
            }
            else if (msg == WM_MOUSEMOVE)
            {
                if (_isRainInteracting) rain.MoveTool(mouseX, mouseY, _windowManager);
            }
            else if (msg == WM_LBUTTONUP)
            {
                if (_isRainInteracting)
                {
                    _isRainInteracting = false;
                    rain.EndTool(mouseX, mouseY, _windowManager);
                    bool consume = _rainConsumedDown;
                    _rainConsumedDown = false;
                    return consume;
                }
            }
            else if (msg == WM_RBUTTONDOWN)
            {
                PlacedBucket b = rain.HitBucket(mouseX, mouseY);
                if (b != null)
                {
                    _isRightClickInteracting = true;
                    rain.EmptyOrRemoveBucket(b);
                    return true; // no desktop context menu
                }
                BusStop st = rain.HitBusStop(mouseX, mouseY);
                if (st != null)
                {
                    _isRightClickInteracting = true;
                    rain.RemoveBusStop(st);
                    return true;
                }
            }
            else if (msg == WM_RBUTTONUP)
            {
                if (_isRightClickInteracting)
                {
                    _isRightClickInteracting = false;
                    return true;
                }
            }
            return false;
        }

        private bool _catRightDown = false;
        private bool _charRightDown = false;

        /// <summary>Human characters in any season: click = wave, drag = carry, right-click = outfit panel / go home.</summary>
        private bool ProcessCharacterHookEvent(int msg, int mouseX, int mouseY, out bool handled)
        {
            handled = false;
            RainManager rain = _particleSystem.Rain;
            if (rain == null) return false;

            if (msg == WM_MOUSEMOVE)
            {
                if (_isCharInteracting) { rain.MoveCharacterInteract(mouseX, mouseY); handled = true; return false; }
            }
            else if (msg == WM_LBUTTONUP)
            {
                if (_isCharInteracting)
                {
                    rain.EndCharacterInteract(mouseX, mouseY, _windowManager);
                    _isCharInteracting = false;
                    handled = true;
                    return true;
                }
            }
            else if (msg == WM_RBUTTONUP)
            {
                if (_charRightDown)
                {
                    _charRightDown = false;
                    _isRightClickInteracting = false;
                    handled = true;
                    return true;
                }
            }
            else if (msg == WM_LBUTTONDOWN)
            {
                if (IsInteracting || rain.Characters.Count == 0) return false;
                EffectType fx = _particleSystem.CurrentEffect;
                if ((fx == EffectType.AutumnLeaves && LeafTools.Current != LeafTool.Hand) ||
                    (fx == EffectType.Rain && RainTools.Current != RainTool.Hand) ||
                    (fx == EffectType.Fireflies && FireflyTools.Current != FireflyTool.Hand) ||
                    (fx == EffectType.Sakura && SakuraTools.Current != SakuraTool.Hand))
                {
                    return false;
                }
                if (fx == EffectType.Rain && rain.HitBucket(mouseX, mouseY) != null) return false;
                if (fx == EffectType.Fireflies && _particleSystem.FireflyJars != null && _particleSystem.FireflyJars.HitJar(mouseX, mouseY) != null) return false;

                if (rain.BeginCharacterInteract(mouseX, mouseY))
                {
                    _isCharInteracting = true;
                    handled = true;
                    return true;
                }
            }
            else if (msg == WM_RBUTTONDOWN)
            {
                if (IsInteracting || rain.Characters.Count == 0) return false;
                EffectType fx = _particleSystem.CurrentEffect;
                if (fx == EffectType.Rain && rain.HitBucket(mouseX, mouseY) != null) return false;
                if (fx == EffectType.Fireflies && _particleSystem.FireflyJars != null && _particleSystem.FireflyJars.HitJar(mouseX, mouseY) != null) return false;

                RainCharacter ch = rain.HitCharacter(mouseX, mouseY);
                if (ch != null)
                {
                    _isRightClickInteracting = true;
                    _charRightDown = true;
                    OpenCharacterPanel(ch);
                    handled = true;
                    return true;
                }
            }
            return false;
        }

        /// <summary>The desktop cat: click = reaction, drag = carry, right-click = go home. handled = the event was the cat's.</summary>
        private bool ProcessCatHookEvent(int msg, int mouseX, int mouseY, out bool handled)
        {
            handled = false;
            CatManager cat = _particleSystem.Cat;
            if (msg == WM_LBUTTONDOWN)
            {
                if (cat.HasAny && !IsInteracting && cat.BeginDrag(mouseX, mouseY))
                {
                    _isCatInteracting = true;
                    handled = true;
                    return true;
                }
            }
            else if (msg == WM_MOUSEMOVE)
            {
                if (_isCatInteracting) { cat.MoveDrag(mouseX, mouseY); handled = true; return false; }
            }
            else if (msg == WM_LBUTTONUP)
            {
                if (_isCatInteracting)
                {
                    cat.EndDrag(mouseX, mouseY, _windowManager);
                    _isCatInteracting = false;
                    handled = true;
                    return true;
                }
            }
            else if (msg == WM_RBUTTONDOWN)
            {
                if (cat.HasAny && !IsInteracting && cat.HandleRightClick(mouseX, mouseY))
                {
                    _isRightClickInteracting = true;
                    _catRightDown = true;
                    handled = true;
                    return true;
                }
            }
            else if (msg == WM_RBUTTONUP)
            {
                if (_catRightDown)
                {
                    _catRightDown = false;
                    _isRightClickInteracting = false;
                    handled = true;
                    return true;
                }
            }
            return false;
        }

        private bool ProcessHookMouseEvent(int msg, MSLLHOOKSTRUCT hook)
        {
            Rectangle bounds = _cachedBounds;
            IntPtr selfHandle = _cachedHandle;
            int tbTop = _taskbarTop;
            int mouseX = hook.pt.x - bounds.Left;
            int mouseY = hook.pt.y - bounds.Top;

            // The cat comes first: it is drawn on top of everything
            bool catHandled;
            bool catConsume = ProcessCatHookEvent(msg, mouseX, mouseY, out catHandled);
            if (catHandled) return catConsume;

            // Human characters come next, across every season
            bool charHandled;
            bool charConsume = ProcessCharacterHookEvent(msg, mouseX, mouseY, out charHandled);
            if (charHandled) return charConsume;

            if (_particleSystem.CurrentEffect == EffectType.Sakura)
            {
                return ProcessSakuraHookEvent(msg, hook, mouseX, mouseY);
            }

            if (_particleSystem.CurrentEffect == EffectType.AutumnLeaves)
            {
                return ProcessLeafHookEvent(msg, hook, mouseX, mouseY);
            }
            if (_particleSystem.CurrentEffect == EffectType.Rain)
            {
                return ProcessRainHookEvent(msg, hook, mouseX, mouseY);
            }
            if (_particleSystem.CurrentEffect == EffectType.Fireflies)
            {
                return ProcessFireflyHookEvent(msg, hook, mouseX, mouseY);
            }

            if (msg == WM_LBUTTONDOWN)
            {
                // 1. Did the user click an existing Snowball / Snowman?
                Snowball hit = _particleSystem.Snowballs.HitTest(mouseX, mouseY);
                if (hit != null)
                {
                    _isHookInteracting = true;
                    _particleSystem.Snowballs.StartDrag(hit, mouseX, mouseY);
                    return true; // Consume event! No Desktop Selection Box!
                }

                // 1.2. Did the user click the Snowplow truck? (Left click reverses direction)
                if (_particleSystem.Snowplow != null && _particleSystem.Snowplow.HitTest(mouseX, mouseY))
                {
                    _particleSystem.Snowplow.ReverseDirection();
                    _particleSystem.SpawnSnowPuff(mouseX, mouseY, 12);
                    return true;
                }

                // 1.5. Did the user click on a Christmas accessory (Delete button, Light handle, Tree, Star, or Gift)?
                bool canInteractChristmas = true;
                if (_particleSystem.Christmas != null && _particleSystem.Christmas.BehindActiveWindows)
                {
                    IntPtr wndUnderCursor = WindowFromPoint(hook.pt);
                    IntPtr rootWnd = GetAncestor(wndUnderCursor, GA_ROOT);
                    if (rootWnd == IntPtr.Zero) rootWnd = wndUnderCursor;
                    if (!IsDesktopOrTaskbarWindow(rootWnd) && rootWnd != selfHandle)
                    {
                        canInteractChristmas = false;
                    }
                }

                if (canInteractChristmas && _particleSystem.Christmas != null)
                {
                    int hitPart;
                    object xHit = _particleSystem.Christmas.HitTest(mouseX, mouseY, out hitPart);
                    if (xHit != null)
                    {
                        if (hitPart == ChristmasManager.PART_DELETE)
                        {
                            _particleSystem.Christmas.RemoveItem(xHit);
                            _particleSystem.SpawnSnowPuff(mouseX, mouseY, 18);
                            return true; // Consume event!
                        }
                        else
                        {
                            _isChristmasInteracting = true;
                            _particleSystem.Christmas.StartDrag(xHit, hitPart, mouseX, mouseY);
                            return true; // Consume event!
                        }
                    }
                }

                // 2. Did the user click on a snow surface?
                if (IsPointOnSnowSurface(mouseX, mouseY, bounds))
                {
                    IntPtr wndUnderCursor = WindowFromPoint(hook.pt);

                    // Allow rolling on desktop or taskbar, or on active floating window snow ledge
                    bool canRoll = false;
                    if (IsDesktopOrTaskbarWindow(wndUnderCursor) || (mouseY >= tbTop - 45 && mouseY <= tbTop + 25))
                    {
                        canRoll = true;
                    }
                    else
                    {
                        // Check if clicking the top snow ledge of an active floating window
                        List<WindowInfo> windows = _windowManager.ActiveWindows;
                        for (int w = 0; w < windows.Count; w++)
                        {
                            WindowInfo win = windows[w];
                            Rectangle b = win.Bounds;
                            if (mouseX >= b.Left && mouseX <= b.Right && mouseY >= b.Top - 35 && mouseY <= b.Top + 6)
                            {
                                canRoll = true;
                                break;
                            }
                        }
                    }

                    if (canRoll)
                    {
                        _isHookInteracting = true;
                        _particleSystem.Snowballs.StartCandidateRoll(mouseX, mouseY);

                        // Consume event on desktop so Windows doesn't create desktop selection rectangle
                        if (IsDesktopWindow(wndUnderCursor))
                        {
                            return true;
                        }
                    }
                }
            }
            else if (msg == WM_MOUSEMOVE)
            {
                if (_isHookInteracting)
                {
                    int floorY = (tbTop > 100 && tbTop < bounds.Height) ? tbTop : bounds.Height;
                    _particleSystem.Snowballs.OnMouseMove(mouseX, mouseY, _windowManager, bounds.Width, floorY, _particleSystem.SpawnSnowPuff);
                }
                else if (_isChristmasInteracting && _particleSystem.Christmas != null)
                {
                    int floorY = (tbTop > 100 && tbTop < bounds.Height) ? tbTop : bounds.Height;
                    _particleSystem.Christmas.OnMouseMove(mouseX, mouseY, _windowManager, bounds.Width, floorY, _particleSystem.SpawnSnowPuff);
                }
            }
            else if (msg == WM_LBUTTONUP)
            {
                if (_isChristmasInteracting && _particleSystem.Christmas != null)
                {
                    _isChristmasInteracting = false;
                    int floorY = (tbTop > 100 && tbTop < bounds.Height) ? tbTop : bounds.Height;
                    _particleSystem.Christmas.OnMouseUp(mouseX, mouseY, _windowManager, floorY, _particleSystem.SpawnSnowPuff);
                    IntPtr wndUnderCursor = WindowFromPoint(hook.pt);
                    if (IsDesktopWindow(wndUnderCursor))
                    {
                        return true;
                    }
                }

                if (_isHookInteracting)
                {
                    _isHookInteracting = false;
                    int floorY = (tbTop > 100 && tbTop < bounds.Height) ? tbTop : bounds.Height;
                    _particleSystem.Snowballs.OnMouseUp(mouseX, mouseY, _windowManager, floorY, _particleSystem.SpawnSnowPuff);
                    IntPtr wndUnderCursor = WindowFromPoint(hook.pt);
                    if (IsDesktopWindow(wndUnderCursor))
                    {
                        return true; // Consume event so desktop doesn't receive mouse-up
                    }
                }
            }
            else if (msg == WM_RBUTTONDOWN)
            {
                // Right-click on Christmas Accessory to immediately delete it!
                bool canInteractChristmas = true;
                if (_particleSystem.Christmas != null && _particleSystem.Christmas.BehindActiveWindows)
                {
                    IntPtr wndUnderCursor = WindowFromPoint(hook.pt);
                    IntPtr rootWnd = GetAncestor(wndUnderCursor, GA_ROOT);
                    if (rootWnd == IntPtr.Zero) rootWnd = wndUnderCursor;
                    if (!IsDesktopOrTaskbarWindow(rootWnd) && rootWnd != selfHandle)
                    {
                        canInteractChristmas = false;
                    }
                }

                if (canInteractChristmas && _particleSystem.Christmas != null)
                {
                    int hitPart;
                    object xHit = _particleSystem.Christmas.HitTest(mouseX, mouseY, out hitPart);
                    if (xHit != null)
                    {
                        _isRightClickInteracting = true;
                        _particleSystem.Christmas.RemoveItem(xHit);
                        _particleSystem.SpawnSnowPuff(mouseX, mouseY, 20);
                        return true;
                    }
                }

                // Right-click Snowplow truck -> toggle Turbo boost!
                if (_particleSystem.Snowplow != null && _particleSystem.Snowplow.HitTest(mouseX, mouseY))
                {
                    _isRightClickInteracting = true;
                    _particleSystem.Snowplow.IsTurbo = !_particleSystem.Snowplow.IsTurbo;
                    _particleSystem.SpawnSnowPuff(mouseX, mouseY, 16);
                    return true;
                }

                Snowball hit = _particleSystem.Snowballs.HitTest(mouseX, mouseY);
                if (hit != null)
                {
                    _isRightClickInteracting = true;
                    if (hit.BallCount >= 3)
                    {
                        // Full snowman: open its dress-up panel (on the UI thread) instead of shattering it
                        Snowball snowman = hit;
                        OverlayForm primary = _primaryOwner ?? this;
                        try { primary.BeginInvoke((MethodInvoker)delegate { primary.ShowSnowmanPanel(snowman); }); } catch { }
                        return true;
                    }
                    _particleSystem.Snowballs.ShatterBall(hit, _particleSystem.SpawnSnowPuff);
                    return true; // Consume event! Shatter into flurry, no desktop context menu!
                }

                // Right-click on snow surface
                if (IsPointOnSnowSurface(mouseX, mouseY, bounds))
                {
                    IntPtr wndUnderCursor = WindowFromPoint(hook.pt);
                    if (IsDesktopWindow(wndUnderCursor))
                    {
                        _isRightClickInteracting = true;
                        _particleSystem.SpawnSnowPuff(mouseX, mouseY, 16);
                        return true; // Consume event so no desktop context menu!
                    }
                }
            }
            else if (msg == WM_RBUTTONUP)
            {
                if (_isRightClickInteracting)
                {
                    _isRightClickInteracting = false;
                    return true;
                }
            }
            else if (msg == WM_MOUSEWHEEL && _particleSystem.Christmas != null)
            {
                bool canInteractChristmas = true;
                if (_particleSystem.Christmas.BehindActiveWindows)
                {
                    IntPtr wndUnderCursor = WindowFromPoint(hook.pt);
                    IntPtr rootWnd = GetAncestor(wndUnderCursor, GA_ROOT);
                    if (rootWnd == IntPtr.Zero) rootWnd = wndUnderCursor;
                    if (!IsDesktopOrTaskbarWindow(rootWnd) && rootWnd != selfHandle)
                    {
                        canInteractChristmas = false;
                    }
                }

                if (canInteractChristmas)
                {
                    int delta = (short)((hook.mouseData >> 16) & 0xFFFF);
                    if (_particleSystem.Christmas.AdjustScaleAt(mouseX, mouseY, delta))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private void RenderLayeredWindow()
        {
            if (_dibHBitmap != IntPtr.Zero && _memDc != IntPtr.Zero)
            {
                if (_bufferGraphics != null) _bufferGraphics.Flush();
                IntPtr screenDc = GetDC(IntPtr.Zero);
                try
                {
                    SIZE size = new SIZE { cx = _dibWidth, cy = _dibHeight };
                    POINT pointSrc = new POINT { x = 0, y = 0 };
                    POINT pointDst = new POINT { x = Bounds.Left, y = Bounds.Top };

                    BLENDFUNCTION blend = new BLENDFUNCTION();
                    blend.BlendOp = AC_SRC_OVER;
                    blend.BlendFlags = 0;
                    blend.SourceConstantAlpha = 255;
                    blend.AlphaFormat = AC_SRC_ALPHA;

                    UpdateLayeredWindow(this.Handle, screenDc, ref pointDst, ref size, _memDc, ref pointSrc, 0, ref blend, ULW_ALPHA);
                }
                finally
                {
                    ReleaseDC(IntPtr.Zero, screenDc);
                }
                return;
            }

            IntPtr fbScreenDc = GetDC(IntPtr.Zero);
            IntPtr fbMemDc = CreateCompatibleDC(fbScreenDc);
            IntPtr hBitmap = IntPtr.Zero;
            IntPtr oldBitmap = IntPtr.Zero;

            try
            {
                hBitmap = _backBuffer.GetHbitmap(Color.FromArgb(0));
                oldBitmap = SelectObject(fbMemDc, hBitmap);

                SIZE size = new SIZE { cx = _backBuffer.Width, cy = _backBuffer.Height };
                POINT pointSrc = new POINT { x = 0, y = 0 };
                POINT pointDst = new POINT { x = Bounds.Left, y = Bounds.Top };

                BLENDFUNCTION blend = new BLENDFUNCTION();
                blend.BlendOp = AC_SRC_OVER;
                blend.BlendFlags = 0;
                blend.SourceConstantAlpha = 255;
                blend.AlphaFormat = AC_SRC_ALPHA;

                UpdateLayeredWindow(this.Handle, fbScreenDc, ref pointDst, ref size, fbMemDc, ref pointSrc, 0, ref blend, ULW_ALPHA);
            }
            finally
            {
                if (oldBitmap != IntPtr.Zero) SelectObject(fbMemDc, oldBitmap);
                if (hBitmap != IntPtr.Zero) DeleteObject(hBitmap);
                DeleteDC(fbMemDc);
                ReleaseDC(IntPtr.Zero, fbScreenDc);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_isPrimary)
                {
                    try { SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged; } catch { }
                    if (_particleSystem != null)
                    {
                        _particleSystem.SnowplowSummoned -= OnPrimarySnowplowSummoned;
                    }
                    StopMouseHookThread();
                    DisposeSecondaryOverlays();
                }
                if (_mouseHook != IntPtr.Zero)
                {
                    UnhookWindowsHookEx(_mouseHook);
                    _mouseHook = IntPtr.Zero;
                }
                if (_isPrimary)
                {
                    try
                    {
                        UnregisterHotKey(this.Handle, HOTKEY_ID);
                    }
                    catch {}
                }
                if (_renderTimer != null)
                {
                    _renderTimer.Stop();
                    _renderTimer.Dispose();
                }
                DisposeBuffers();
            }
            base.Dispose(disposing);
        }
    }
}
