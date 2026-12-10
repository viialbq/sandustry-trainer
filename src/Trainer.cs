using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.WebSockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace SandustryTrainer
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                try
                {
                    File.WriteAllText(Path.Combine(Application.StartupPath, "trainer_error.log"), ex.ToString(), Encoding.UTF8);
                }
                catch { }
                MessageBox.Show(ex.ToString(), "Sandustry Trainer — ошибка");
            }
        }
    }

    // Минимальный CDP-клиент поверх ClientWebSocket.
    sealed class CdpClient : IDisposable
    {
        ClientWebSocket _ws;
        int _nextId;
        readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        readonly JavaScriptSerializer _js = new JavaScriptSerializer();

        public bool IsOpen { get { ClientWebSocket w = _ws; return w != null && w.State == WebSocketState.Open; } }

        public async Task ConnectAsync(string url)
        {
            CloseSocket();
            _ws = new ClientWebSocket();
            _ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(15);
            await _ws.ConnectAsync(new Uri(url), CancellationToken.None).ConfigureAwait(false);
        }

        void CloseSocket()
        {
            if (_ws != null)
            {
                try { _ws.Dispose(); } catch { }
                _ws = null;
            }
        }

        public async Task<string> EvalAsync(string expr, bool awaitPromise, int timeoutMs)
        {
            await _gate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (!IsOpen) throw new InvalidOperationException("Нет соединения с игрой.");

                int id = Interlocked.Increment(ref _nextId);
                var msg = new Dictionary<string, object>();
                msg["id"] = id;
                msg["method"] = "Runtime.evaluate";
                var prm = new Dictionary<string, object>();
                prm["expression"] = expr;
                prm["awaitPromise"] = awaitPromise;
                prm["returnByValue"] = true;
                prm["userGesture"] = true;
                msg["params"] = prm;

                await SendText(_js.Serialize(msg)).ConfigureAwait(false);

                using (var cts = new CancellationTokenSource(timeoutMs))
                {
                    while (true)
                    {
                        string text = await ReceiveText(cts.Token).ConfigureAwait(false);
                        var d = _js.DeserializeObject(text) as Dictionary<string, object>;
                        if (d == null || !d.ContainsKey("id")) continue;
                        int rid;
                        try { rid = Convert.ToInt32(d["id"]); } catch { continue; }
                        if (rid != id) continue;
                        if (d.ContainsKey("error"))
                            throw new Exception("CDP: " + _js.Serialize(d["error"]));
                        var result = d["result"] as Dictionary<string, object>;
                        if (result == null) return null;
                        if (result.ContainsKey("exceptionDetails"))
                            throw new Exception("Ошибка JS: " + _js.Serialize(result["exceptionDetails"]));
                        var r = result["result"] as Dictionary<string, object>;
                        if (r == null) return null;
                        if (!r.ContainsKey("value")) return null;
                        object v = r["value"];
                        if (v == null) return "null";
                        string sv = v as string;
                        return sv != null ? sv : _js.Serialize(v);
                    }
                }
            }
            finally
            {
                _gate.Release();
            }
        }

        async Task SendText(string s)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(s);
            await _ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None).ConfigureAwait(false);
        }

        async Task<string> ReceiveText(CancellationToken ct)
        {
            var buf = new byte[81920];
            using (var ms = new MemoryStream())
            {
                while (true)
                {
                    WebSocketReceiveResult r = await _ws.ReceiveAsync(new ArraySegment<byte>(buf), ct).ConfigureAwait(false);
                    if (r.MessageType == WebSocketMessageType.Close)
                        throw new Exception("Соединение закрыто игрой.");
                    ms.Write(buf, 0, r.Count);
                    if (r.EndOfMessage) break;
                }
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        public void Dispose()
        {
            CloseSocket();
            _gate.Dispose();
        }
    }

    public sealed class KeySpec
    {
        public int Vk { get; set; }
        public int Mods { get; set; }
    }

    public sealed class Settings
    {
        public int ResourceId { get; set; }
        public int Count { get; set; }
        public Dictionary<string, KeySpec> Binds { get; set; }

        public Settings()
        {
            ResourceId = 7;
            Count = 100;
            Binds = new Dictionary<string, KeySpec>();
        }
    }

    sealed class ResourceItem
    {
        public int Id;
        public string Name;
        public int Matter;
        public ResourceItem(int id, string name, int matter) { Id = id; Name = name; Matter = matter; }
        public override string ToString()
        {
            string kind = "";
            if (Matter == 2) kind = "  · жидкость";
            else if (Matter == 4) kind = "  · газ";
            else if (Matter == 8) kind = "  · порошок";
            return Name + kind + "    #" + Id;
        }
    }

    sealed class FlatButton : Button
    {
        public Color NormalColor = Color.FromArgb(52, 55, 62);
        public Color HoverColor = Color.FromArgb(64, 68, 77);
        public Color PressColor = Color.FromArgb(44, 47, 53);

        public FlatButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            BackColor = NormalColor;
            ForeColor = Color.FromArgb(228, 230, 234);
        }

        protected override void OnMouseEnter(EventArgs e) { BackColor = HoverColor; base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { BackColor = NormalColor; base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { BackColor = PressColor; base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { BackColor = HoverColor; base.OnMouseUp(e); }
    }

    sealed class Section : Panel
    {
        public string Title;
        public Section(string title)
        {
            Title = title;
            BackColor = Color.FromArgb(38, 40, 45);
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var p = new Pen(Color.FromArgb(52, 55, 62)))
                e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            using (var b = new SolidBrush(Color.FromArgb(150, 156, 164)))
                e.Graphics.DrawString(Title, new Font("Segoe UI", 8.5f, FontStyle.Bold), b, 12, 9);
        }
    }

    sealed class KeyCaptureForm : Form
    {
        public int Vk;
        public int Mods;
        public bool Captured;
        Label _hint;

        public KeyCaptureForm()
        {
            Text = "Назначение клавиши";
            ClientSize = new Size(380, 136);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            BackColor = Color.FromArgb(32, 34, 38);
            ForeColor = Color.Gainsboro;
            Font = new Font("Segoe UI", 9.5f);
            KeyPreview = true;

            var title = new Label();
            title.SetBounds(20, 18, 340, 24);
            title.Text = "Нажмите клавишу";
            title.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
            Controls.Add(title);

            _hint = new Label();
            _hint.SetBounds(20, 52, 340, 40);
            _hint.Text = "Можно с Ctrl / Alt / Shift.\nEsc — отмена, Delete — снять привязку.";
            _hint.ForeColor = Color.FromArgb(150, 156, 164);
            Controls.Add(_hint);

            var cancel = new FlatButton();
            cancel.SetBounds(240, 96, 120, 28);
            cancel.Text = "Отмена";
            cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(cancel);

            KeyDown += OnKeyDown;
        }

        void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { Captured = false; DialogResult = DialogResult.Cancel; Close(); return; }
            if (e.KeyCode == Keys.Delete) { Captured = false; Vk = 0; DialogResult = DialogResult.Abort; Close(); return; }
            if (e.KeyCode == Keys.ControlKey || e.KeyCode == Keys.ShiftKey || e.KeyCode == Keys.Menu ||
                e.KeyCode == Keys.LWin || e.KeyCode == Keys.RWin || e.KeyCode == Keys.LControlKey ||
                e.KeyCode == Keys.RControlKey || e.KeyCode == Keys.LShiftKey || e.KeyCode == Keys.RShiftKey)
                return;

            Vk = (int)e.KeyCode;
            Mods = 0;
            if (e.Control) Mods |= 0x2;
            if (e.Alt) Mods |= 0x1;
            if (e.Shift) Mods |= 0x4;
            Captured = true;
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    sealed class MainForm : Form
    {
        const string DebugPort = "9222";
        const string LocalUrl = "http://127.0.0.1:" + DebugPort + "/json/list";

        const int MOD_ALT = 0x1;
        const int MOD_CONTROL = 0x2;
        const int MOD_SHIFT = 0x4;
        const int VK_INSERT = 0x2D;
        const int VK_OEM_3 = 0xC0;

        const int WH_KEYBOARD_LL = 13;
        const int WM_KEYDOWN = 0x0100;
        const int WM_KEYUP = 0x0101;
        const int WM_SYSKEYDOWN = 0x0104;
        const int WM_SYSKEYUP = 0x0105;
        const int VK_CONTROL = 0x11;
        const int VK_MENU = 0x12;
        const int VK_SHIFT = 0x10;

        [StructLayout(LayoutKind.Sequential)]
        struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        static readonly Color C_BG = Color.FromArgb(30, 31, 34);
        static readonly Color C_CARD = Color.FromArgb(38, 40, 45);
        static readonly Color C_TEXT = Color.FromArgb(228, 230, 234);
        static readonly Color C_MUTED = Color.FromArgb(150, 156, 164);
        static readonly Color C_ACCENT = Color.FromArgb(224, 180, 74);
        static readonly Color C_GREEN = Color.FromArgb(123, 196, 127);
        static readonly Color C_RED = Color.FromArgb(224, 108, 117);
        static readonly Color C_GOLD = Color.FromArgb(224, 180, 74);

        [DllImport("user32.dll", SetLastError = true)]
        static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")]
        static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
        static extern IntPtr GetModuleHandle(string lpModuleName);
        [DllImport("user32.dll")]
        static extern short GetAsyncKeyState(int vKey);

        CdpClient _cdp = new CdpClient();
        readonly JavaScriptSerializer _js = new JavaScriptSerializer();
        readonly string _bootstrap;
        readonly string _goldJs;
        readonly string _fluxJs;
        readonly string _spawnJs;
        readonly string _tickJs;
        readonly string _listJs;
        string _exePath;
        bool _busy;
        bool _polling;
        bool _suppressChecks;

        Settings _settings;
        List<ResourceItem> _elements = new List<ResourceItem>();
        readonly Dictionary<string, KeySpec> _binds = new Dictionary<string, KeySpec>();
        readonly Dictionary<string, Button> _bindButtons = new Dictionary<string, Button>();

        Label _status;
        RichTextBox _log;
        ComboBox _cmbResource;
        NumericUpDown _numCount;
        CheckBox _chkStam;
        CheckBox _chkClip;
        Button _btnSpawn;
        System.Windows.Forms.Timer _timer;
        string _selectedResourceId = "";
        IntPtr _hook = IntPtr.Zero;
        LowLevelKeyboardProc _hookProc;
        readonly HashSet<int> _downKeys = new HashSet<int>();

        public MainForm()
        {
            _bootstrap = LoadResource("bootstrap.js");
            _goldJs = LoadResource("gold.js");
            _fluxJs = LoadResource("fluxite.js");
            _spawnJs = LoadResource("spawn.js");
            _tickJs = LoadResource("tick.js");
            _listJs = LoadResource("list_elements.js");

            _exePath = FindGameExe();
            LoadSettings();

            Text = "Sandustry Trainer 0.6.1";
            ClientSize = new Size(560, 672);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = C_BG;
            ForeColor = C_TEXT;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;

            BuildUi();
            LoadEmbeddedElements();

            try
            {
                if (_exePath != null)
                {
                    Icon ico = Icon.ExtractAssociatedIcon(_exePath);
                    if (ico != null) Icon = ico;
                }
            }
            catch { }

            Shown += async (s, e) => await ConnectFlow(true);
            FormClosing += (s, e) => SaveSettings();

            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = 3000;
            _timer.Tick += async (s, e) => await PollStatus();
            _timer.Start();
        }

        // ---------- интерфейс ----------

        void BuildUi()
        {
            var header = new Panel();
            header.SetBounds(0, 0, 560, 72);
            header.BackColor = Color.FromArgb(36, 38, 43);
            header.Paint += delegate(object s, PaintEventArgs e)
            {
                using (var b = new SolidBrush(C_ACCENT))
                    e.Graphics.FillRectangle(b, 0, 70, Width, 2);
            };
            Controls.Add(header);

            var title = new Label();
            title.SetBounds(18, 12, 360, 28);
            title.Text = "SANDUSTRY TRAINER";
            title.Font = new Font("Segoe UI", 13.5f, FontStyle.Bold);
            title.ForeColor = C_ACCENT;
            header.Controls.Add(title);

            var sub = new Label();
            sub.SetBounds(18, 40, 360, 20);
            sub.Text = "v0.6.1 · только для одиночной игры";
            sub.Font = new Font("Segoe UI", 8.5f);
            sub.ForeColor = C_MUTED;
            header.Controls.Add(sub);

            var hint = new Label();
            hint.SetBounds(370, 16, 172, 40);
            hint.Text = "Insert / ~\nпоказать-скрыть";
            hint.TextAlign = ContentAlignment.MiddleRight;
            hint.Font = new Font("Segoe UI", 8.5f);
            hint.ForeColor = C_MUTED;
            header.Controls.Add(hint);

            _status = new Label();
            _status.SetBounds(18, 82, 524, 22);
            _status.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _status.ForeColor = Color.Gray;
            _status.Text = "●  Поиск игры…";
            Controls.Add(_status);

            // Быстрые действия
            var quick = new Section("БЫСТРЫЕ ДЕЙСТВИЯ");
            quick.SetBounds(18, 110, 524, 190);
            Controls.Add(quick);

            var gold = MakePrimaryButton("Золото ×1000", 14, 26, 300, 38);
            gold.Click += async (s, e) => await RunGold();
            quick.Controls.Add(gold);
            quick.Controls.Add(MakeBindButton("gold", 324, 26, 112, 38));

            var flux = MakeButton("Поточник (fluxite) ×25", 14, 72, 300, 38);
            flux.Click += async (s, e) => await RunFlux();
            quick.Controls.Add(flux);
            quick.Controls.Add(MakeBindButton("flux", 324, 72, 112, 38));

            _chkStam = MakeCheck("Бесконечная стамина", 14, 120, 296, 24);
            _chkStam.CheckedChanged += async (s, e) => { if (!_suppressChecks) await RunTick(false); };
            quick.Controls.Add(_chkStam);
            quick.Controls.Add(MakeBindButton("stamina", 324, 117, 112, 30));

            _chkClip = MakeCheck("Noclip — сквозь землю и постройки", 14, 152, 296, 24);
            _chkClip.CheckedChanged += async (s, e) => { if (!_suppressChecks) await RunTick(false); };
            quick.Controls.Add(_chkClip);
            quick.Controls.Add(MakeBindButton("noclip", 324, 149, 112, 30));

            // Спавн ресурса
            var spawn = new Section("СПАВН РЕСУРСА — В ТОЧКЕ КУРСОРА");
            spawn.SetBounds(18, 312, 524, 160);
            Controls.Add(spawn);

            var lblRes = new Label();
            lblRes.SetBounds(14, 28, 56, 20);
            lblRes.Text = "Ресурс";
            lblRes.ForeColor = C_MUTED;
            spawn.Controls.Add(lblRes);

            _cmbResource = new ComboBox();
            _cmbResource.SetBounds(74, 25, 316, 26);
            _cmbResource.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbResource.FlatStyle = FlatStyle.Flat;
            _cmbResource.BackColor = Color.FromArgb(46, 48, 54);
            _cmbResource.ForeColor = C_TEXT;
            _cmbResource.Font = new Font("Segoe UI", 9.5f);
            _cmbResource.SelectedIndexChanged += (s, e) => { var it = _cmbResource.SelectedItem as ResourceItem; if (it != null) _selectedResourceId = it.Id.ToString(); };
            spawn.Controls.Add(_cmbResource);
            spawn.Controls.Add(MakeBindButton("spawn", 398, 24, 112, 28));

            var lblCount = new Label();
            lblCount.SetBounds(14, 62, 56, 20);
            lblCount.Text = "Кол-во";
            lblCount.ForeColor = C_MUTED;
            spawn.Controls.Add(lblCount);

            _numCount = new NumericUpDown();
            _numCount.SetBounds(74, 59, 110, 26);
            _numCount.Minimum = 1;
            _numCount.Maximum = 20000;
            _numCount.Increment = 50;
            _numCount.Value = _settings.Count < 1 ? 100 : (_settings.Count > 20000 ? 20000 : _settings.Count);
            _numCount.BackColor = Color.FromArgb(46, 48, 54);
            _numCount.ForeColor = C_TEXT;
            _numCount.BorderStyle = BorderStyle.FixedSingle;
            _numCount.Font = new Font("Segoe UI", 9.5f);
            spawn.Controls.Add(_numCount);

            var numHint = new Label();
            numHint.SetBounds(192, 62, 320, 20);
            numHint.Text = "от 1 до 20 000";
            numHint.ForeColor = Color.FromArgb(110, 115, 122);
            numHint.Font = new Font("Segoe UI", 8.5f);
            spawn.Controls.Add(numHint);

            _btnSpawn = MakePrimaryButton("Спавнить у курсора", 14, 96, 496, 40);
            _btnSpawn.Click += async (s, e) => await RunSpawn();
            spawn.Controls.Add(_btnSpawn);

            // Журнал
            var logSection = new Section("ЖУРНАЛ");
            logSection.SetBounds(18, 482, 524, 124);
            Controls.Add(logSection);

            _log = new RichTextBox();
            _log.SetBounds(10, 24, 504, 90);
            _log.Multiline = true;
            _log.ReadOnly = true;
            _log.ScrollBars = RichTextBoxScrollBars.Vertical;
            _log.BackColor = Color.FromArgb(23, 24, 27);
            _log.ForeColor = Color.FromArgb(200, 204, 210);
            _log.BorderStyle = BorderStyle.None;
            _log.Font = new Font("Consolas", 8.5f);
            _log.DetectUrls = false;
            logSection.Controls.Add(_log);

            var reconnect = MakeButton("Переподключиться", 18, 614, 250, 32);
            reconnect.Click += async (s, e) => { ResetConnection(); await ConnectFlow(false); };
            Controls.Add(reconnect);

            var clear = MakeButton("Очистить журнал", 292, 614, 250, 32);
            clear.Click += (s, e) => { _log.Clear(); };
            Controls.Add(clear);

            var footer = new Label();
            footer.SetBounds(18, 650, 524, 16);
            footer.Text = "Сохранение игры не затрагивается. Клавиши работают поверх игры.";
            footer.Font = new Font("Segoe UI", 7.5f);
            footer.ForeColor = Color.FromArgb(110, 115, 122);
            Controls.Add(footer);
        }

        FlatButton MakeButton(string text, int x, int y, int w, int h)
        {
            var b = new FlatButton();
            b.SetBounds(x, y, w, h);
            b.Text = text;
            b.Font = new Font("Segoe UI", 9.5f);
            return b;
        }

        FlatButton MakePrimaryButton(string text, int x, int y, int w, int h)
        {
            var b = MakeButton(text, x, y, w, h);
            b.NormalColor = Color.FromArgb(64, 58, 40);
            b.HoverColor = Color.FromArgb(84, 75, 49);
            b.PressColor = Color.FromArgb(52, 47, 33);
            b.ForeColor = C_ACCENT;
            b.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            return b;
        }

        CheckBox MakeCheck(string text, int x, int y, int w, int h)
        {
            var c = new CheckBox();
            c.SetBounds(x, y, w, h);
            c.Text = text;
            c.ForeColor = C_TEXT;
            c.BackColor = C_CARD;
            c.FlatStyle = FlatStyle.Flat;
            return c;
        }

        Button MakeBindButton(string action, int x, int y, int w, int h)
        {
            var b = MakeButton("", x, y, w, h);
            b.Font = new Font("Segoe UI", 8.5f);
            b.ForeColor = C_MUTED;
            b.NormalColor = Color.FromArgb(46, 48, 54);
            b.HoverColor = Color.FromArgb(56, 59, 66);
            b.PressColor = Color.FromArgb(40, 42, 47);
            b.Click += (s, e) => CaptureKey(action);
            _bindButtons[action] = b;
            return b;
        }

        // ---------- ресурсы ----------

        static string LoadResource(string name)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if (s == null) throw new Exception("resource not found: " + name);
                using (var r = new StreamReader(s, Encoding.UTF8))
                    return r.ReadToEnd();
            }
        }

        static bool Spawnable(ResourceItem it)
        {
            if (it.Id <= 0) return false;
            if (it.Id == 2 || it.Id == 34 || it.Id == 38 || it.Id == 39 || it.Id == 40 || it.Id == 42) return false;
            if (string.IsNullOrEmpty(it.Name)) return false;
            bool digits = true;
            for (int i = 0; i < it.Name.Length; i++)
            {
                char c = it.Name[i];
                if (c < '0' || c > '9') { digits = false; break; }
            }
            if (digits) return false;
            return true;
        }

        void LoadEmbeddedElements()
        {
            try
            {
                string body = LoadResource("elements.json");
                var arr = _js.DeserializeObject(body) as object[];
                if (arr == null) return;
                var list = new List<ResourceItem>();
                foreach (object o in arr)
                {
                    var d = o as Dictionary<string, object>;
                    if (d == null) continue;
                    int id = d.ContainsKey("id") && d["id"] != null ? Convert.ToInt32(d["id"]) : 0;
                    string name = d.ContainsKey("name") ? Convert.ToString(d["name"]) : "";
                    int matter = d.ContainsKey("matter") && d["matter"] != null ? Convert.ToInt32(d["matter"]) : 0;
                    var it = new ResourceItem(id, name, matter);
                    if (Spawnable(it)) list.Add(it);
                }
                if (list.Count == 0) return;
                list.Sort(delegate(ResourceItem a, ResourceItem b) { return StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name); });
                _elements = list;
                FillResourceCombo();
            }
            catch { }
        }

        void FillResourceCombo()
        {
            _cmbResource.BeginUpdate();
            _cmbResource.Items.Clear();
            foreach (ResourceItem it in _elements) _cmbResource.Items.Add(it);
            _cmbResource.EndUpdate();
            SelectResource(_settings.ResourceId);
        }

        void SelectResource(int id)
        {
            int idx = -1;
            for (int i = 0; i < _cmbResource.Items.Count; i++)
            {
                var it = _cmbResource.Items[i] as ResourceItem;
                if (it != null && it.Id == id) { idx = i; break; }
            }
            if (idx < 0)
            {
                for (int i = 0; i < _cmbResource.Items.Count; i++)
                {
                    var it = _cmbResource.Items[i] as ResourceItem;
                    if (it != null && it.Id == 7) { idx = i; break; }
                }
            }
            if (idx < 0 && _cmbResource.Items.Count > 0) idx = 0;
            if (idx >= 0) _cmbResource.SelectedIndex = idx;
        }

        async Task RefreshResourcesFromGame()
        {
            try
            {
                string r = await _cdp.EvalAsync(_listJs, false, 10000);
                var arr = _js.DeserializeObject(r) as object[];
                if (arr == null || arr.Length == 0) return;
                var list = new List<ResourceItem>();
                foreach (object o in arr)
                {
                    var d = o as Dictionary<string, object>;
                    if (d == null) continue;
                    int id = d.ContainsKey("id") && d["id"] != null ? Convert.ToInt32(d["id"]) : 0;
                    string name = d.ContainsKey("name") ? Convert.ToString(d["name"]) : "";
                    int matter = d.ContainsKey("matter") && d["matter"] != null ? Convert.ToInt32(d["matter"]) : 0;
                    var it = new ResourceItem(id, name, matter);
                    if (Spawnable(it)) list.Add(it);
                }
                if (list.Count == 0) return;
                list.Sort(delegate(ResourceItem a, ResourceItem b) { return StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name); });
                int keep = 7;
                var cur = _cmbResource.SelectedItem as ResourceItem;
                if (cur != null) keep = cur.Id;
                _elements = list;
                FillResourceCombo();
                SelectResource(keep);
                var sel = _cmbResource.SelectedItem as ResourceItem;
                Log("Ресурсы: " + _cmbResource.Items.Count + " шт., выбран «" + (sel != null ? sel.Name : "—") + "».", C_MUTED);
            }
            catch (Exception e) { Log("Список ресурсов: " + e.Message, C_MUTED); }
        }

        // ---------- настройки и клавиши ----------

        string SettingsPath
        {
            get { return Path.Combine(Application.StartupPath, "SandustryTrainer.json"); }
        }

        void LoadSettings()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    string body = File.ReadAllText(SettingsPath, Encoding.UTF8);
                    var st = _js.Deserialize<Settings>(body);
                    if (st != null) _settings = st;
                }
            }
            catch { }
            if (_settings == null) _settings = new Settings();
            if (_settings.Binds == null) _settings.Binds = new Dictionary<string, KeySpec>();
            _binds.Clear();
            foreach (var kv in _settings.Binds)
                if (kv.Value != null && kv.Value.Vk > 0) _binds[kv.Key] = kv.Value;
        }

        void SaveSettings()
        {
            try
            {
                _settings.ResourceId = 7;
                var it = _cmbResource.SelectedItem as ResourceItem;
                if (it != null) _settings.ResourceId = it.Id;
                _settings.Count = (int)_numCount.Value;
                _settings.Binds = new Dictionary<string, KeySpec>(_binds);
                File.WriteAllText(SettingsPath, _js.Serialize(_settings), Encoding.UTF8);
            }
            catch { }
        }

        static string KeyText(KeySpec k)
        {
            if (k == null || k.Vk <= 0) return "—";
            string s = "";
            if ((k.Mods & MOD_CONTROL) != 0) s += "Ctrl+";
            if ((k.Mods & MOD_ALT) != 0) s += "Alt+";
            if ((k.Mods & MOD_SHIFT) != 0) s += "Shift+";
            Keys key = (Keys)k.Vk;
            string n = key.ToString();
            if (key == Keys.Oemtilde) n = "~";
            else if (key == Keys.OemMinus) n = "-";
            else if (key == Keys.Oemplus) n = "=";
            else if (key == Keys.OemOpenBrackets) n = "[";
            else if (key == Keys.OemCloseBrackets) n = "]";
            else if (key == Keys.OemPipe) n = "\\";
            else if (key == Keys.OemSemicolon) n = ";";
            else if (key == Keys.OemQuotes) n = "'";
            else if (key == Keys.Oemcomma) n = ",";
            else if (key == Keys.OemPeriod) n = ".";
            else if (key == Keys.OemQuestion) n = "/";
            return s + n;
        }

        void UpdateBindLabels()
        {
            foreach (var kv in _bindButtons)
            {
                KeySpec spec;
                _binds.TryGetValue(kv.Key, out spec);
                kv.Value.Text = "Клавиша: " + KeyText(spec);
                kv.Value.ForeColor = spec != null && spec.Vk > 0 ? C_TEXT : C_MUTED;
            }
        }

        void CaptureKey(string action)
        {
            using (var f = new KeyCaptureForm())
            {
                DialogResult r = f.ShowDialog(this);
                if (r == DialogResult.Abort)
                {
                    ApplyBind(action, null);
                    return;
                }
                if (r == DialogResult.OK && f.Captured)
                {
                    var spec = new KeySpec();
                    spec.Vk = f.Vk;
                    spec.Mods = f.Mods;
                    ApplyBind(action, spec);
                }
            }
        }

        void ApplyBind(string action, KeySpec spec)
        {
            if (spec != null)
            {
                if (spec.Vk == VK_INSERT || spec.Vk == VK_OEM_3)
                {
                    Log("Клавиши Insert и ~ заняты окном трейнера.", C_RED);
                    return;
                }
                foreach (var kv in _binds)
                {
                    if (kv.Key != action && kv.Value != null && kv.Value.Vk == spec.Vk && kv.Value.Mods == spec.Mods)
                    {
                        Log("Эта клавиша уже назначена на «" + ActionName(kv.Key) + "».", C_RED);
                        return;
                    }
                }
            }

            if (spec == null)
            {
                _binds.Remove(action);
                SaveSettings();
                UpdateBindLabels();
                Log("Привязка снята.", C_MUTED);
                return;
            }

            _binds[action] = spec;
            SaveSettings();
            UpdateBindLabels();
            Log("«" + ActionName(action) + "» → " + KeyText(spec) + " · срабатывает, когда активно окно игры, и не блокирует ввод.", C_TEXT);
        }

        static string ActionName(string action)
        {
            switch (action)
            {
                case "gold": return "Золото ×1000";
                case "flux": return "Поточник ×25";
                case "spawn": return "Спавн ресурса";
                case "stamina": return "Стамина";
                case "noclip": return "Noclip";
            }
            return action;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            InstallKeyboardHook();
            UpdateBindLabels();
        }

        void InstallKeyboardHook()
        {
            if (_hook != IntPtr.Zero) return;
            _hookProc = HookProc;
            _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _hookProc, GetModuleHandle(null), 0);
            if (_hook == IntPtr.Zero)
                Log("Не удалось включить горячие клавиши (код " + Marshal.GetLastWin32Error() + ").", C_RED);
            else
                Log("Горячие клавиши активны поверх игры и не блокируют ввод.", C_MUTED);
        }

        void UninstallKeyboardHook()
        {
            if (_hook == IntPtr.Zero) return;
            try { UnhookWindowsHookEx(_hook); } catch { }
            _hook = IntPtr.Zero;
        }

        IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (nCode >= 0)
                {
                    int msg = wParam.ToInt32();
                    var k = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
                    int vk = (int)k.vkCode;
                    if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
                    {
                        if (_downKeys.Add(vk))
                            OnGlobalKeyDown(vk);
                    }
                    else if (msg == WM_KEYUP || msg == WM_SYSKEYUP)
                    {
                        _downKeys.Remove(vk);
                    }
                }
            }
            catch { }
            return CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        void OnGlobalKeyDown(int vk)
        {
            int mods = CurrentModifiers();
            bool game = IsGameForeground();
            bool self = GetForegroundWindow() == Handle;

            if (game)
            {
                if (mods == 0 && vk == VK_INSERT) { BeginInvoke(new Action(ToggleVisible)); return; }
                if (mods == 0 && vk == VK_OEM_3) { BeginInvoke(new Action(ToggleTildeSafe)); return; }
                foreach (var kv in _binds)
                {
                    if (kv.Value != null && kv.Value.Vk == vk && kv.Value.Mods == mods)
                    {
                        string action = kv.Key;
                        BeginInvoke(new Action<string>(FireActionSafe), action);
                        return;
                    }
                }
                return;
            }

            if (self && mods == 0 && vk == VK_INSERT)
                BeginInvoke(new Action(ToggleVisible));
        }

        async void ToggleTildeSafe()
        {
            if (await GameTextInputActive()) return;
            ToggleVisible();
        }

        async void FireActionSafe(string action)
        {
            // Если в игре открыто поле ввода, не мешаем печатать.
            if (await GameTextInputActive()) return;
            FireAction(action);
        }

        async Task<bool> GameTextInputActive()
        {
            try
            {
                if (!_cdp.IsOpen) return false;
                string r = await _cdp.EvalAsync(
                    "(()=>{const a=document.activeElement;return !!(a&&(a.tagName==='INPUT'||a.tagName==='TEXTAREA'||a.isContentEditable));})()",
                    false, 800);
                return r == "true";
            }
            catch { return false; }
        }

        void FireAction(string action)
        {
            if (action == "gold") { var t = RunGold(); return; }
            if (action == "flux") { var t = RunFlux(); return; }
            if (action == "spawn") { var t = RunSpawn(); return; }
            if (action == "stamina") { _chkStam.Checked = !_chkStam.Checked; return; }
            if (action == "noclip") { _chkClip.Checked = !_chkClip.Checked; return; }
        }

        static int CurrentModifiers()
        {
            int mods = 0;
            if ((GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0) mods |= MOD_CONTROL;
            if ((GetAsyncKeyState(VK_MENU) & 0x8000) != 0) mods |= MOD_ALT;
            if ((GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0) mods |= MOD_SHIFT;
            return mods;
        }

        static bool IsGameForeground()
        {
            IntPtr h = GetForegroundWindow();
            if (h == IntPtr.Zero) return false;
            uint pid;
            GetWindowThreadProcessId(h, out pid);
            if (pid == 0) return false;
            try
            {
                using (Process p = Process.GetProcessById((int)pid))
                    return string.Equals(p.ProcessName, "Sandustry", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        void ToggleVisible()
        {
            if (Visible && ContainsFocus)
            {
                Hide();
                return;
            }
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            BringToFront();
        }

        // ---------- журнал и статус ----------

        void Log(string msg)
        {
            Log(msg, C_TEXT);
        }

        void Log(string msg, Color color)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string, Color>(Log), msg, color); return; }
            _log.SelectionStart = _log.TextLength;
            _log.SelectionLength = 0;
            _log.SelectionColor = color;
            _log.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + msg + Environment.NewLine);
            _log.ScrollToCaret();
        }

        void SetStatus(string text, Color color)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string, Color>(SetStatus), text, color); return; }
            _status.Text = text;
            _status.ForeColor = color;
        }

        // ---------- подключение ----------

        void ResetConnection()
        {
            try { _cdp.Dispose(); } catch { }
            _cdp = new CdpClient();
        }

        static string FindGameExe()
        {
            string local = Path.Combine(Application.StartupPath, "Sandustry.exe");
            if (File.Exists(local)) return local;
            return null;
        }

        static string HttpGet(string url, int timeoutMs)
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                return sr.ReadToEnd();
        }

        string FindPageWs()
        {
            try
            {
                string body = HttpGet(LocalUrl, 2000);
                var arr = _js.DeserializeObject(body) as object[];
                if (arr == null) return null;
                foreach (object o in arr)
                {
                    var d = o as Dictionary<string, object>;
                    if (d == null) continue;
                    if (Convert.ToString(d.ContainsKey("type") ? d["type"] : null) != "page") continue;
                    string ws = Convert.ToString(d.ContainsKey("webSocketDebuggerUrl") ? d["webSocketDebuggerUrl"] : null);
                    if (!string.IsNullOrEmpty(ws)) return ws;
                }
            }
            catch { }
            return null;
        }

        async Task<string> WaitForPageWs(int timeoutMs)
        {
            int waited = 0;
            while (waited < timeoutMs)
            {
                string ws = FindPageWs();
                if (ws != null) return ws;
                await Task.Delay(600);
                waited += 600;
            }
            return null;
        }

        static bool AnyGameProcess()
        {
            try { return Process.GetProcessesByName("Sandustry").Length > 0; }
            catch { return false; }
        }

        async Task ConnectFlow(bool auto)
        {
            if (_busy) return;
            _busy = true;
            SetStatus("●  Поиск игры…", C_GOLD);
            try
            {
                string ws = FindPageWs();
                if (ws == null)
                {
                    if (AnyGameProcess())
                    {
                        DialogResult r = MessageBox.Show(this,
                            "Игра уже запущена, но без порта отладки.\n\nПерезапустить игру? Перед выходом она сохранится автоматически.",
                            "Sandustry Trainer", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                        if (r != DialogResult.Yes)
                        {
                            SetStatus("●  Не подключено", C_RED);
                            Log("Перезапуск отменён. Закройте игру и нажмите «Переподключиться».", C_MUTED);
                            return;
                        }
                        Log("Закрываю игру…");
                        CloseGame();
                    }
                    if (!AnyGameProcess())
                    {
                        Log("Запускаю Sandustry с отладочным портом…");
                        if (!LaunchGame())
                        {
                            SetStatus("●  Не подключено", C_RED);
                            return;
                        }
                    }
                    ws = await WaitForPageWs(60000);
                }

                if (ws == null)
                {
                    SetStatus("●  Не удалось подключиться", C_RED);
                    Log("Порт 9222 не отвечает. Проверьте, что игра запущена.", C_RED);
                    return;
                }

                await ConnectAndInit(ws);
            }
            catch (Exception e)
            {
                SetStatus("●  Ошибка", C_RED);
                Log("Ошибка подключения: " + e.Message, C_RED);
            }
            finally
            {
                _busy = false;
            }
        }

        async Task<bool> ConnectAndInit(string ws)
        {
            if (!_cdp.IsOpen)
            {
                await _cdp.ConnectAsync(ws);
                Log("Подключено к игре (порт " + DebugPort + ").", C_GREEN);
            }

            for (int attempt = 0; attempt < 2; attempt++)
            {
                string active = null;
                try { active = await _cdp.EvalAsync("localStorage.getItem('debug.active')", false, 5000); }
                catch (Exception e) { Log("Проверка debug.active: " + e.Message, C_MUTED); }

                if (active == "true") break;

                Log("Включаю встроенный отладочный режим (одна перезагрузка)…", C_GOLD);
                try { await _cdp.EvalAsync("localStorage.setItem('debug.active','true')", false, 5000); } catch { }
                try { await _cdp.EvalAsync("location.reload()", false, 2000); } catch { }
                ResetConnection();
                await Task.Delay(2500);
                string ws2 = await WaitForPageWs(30000);
                if (ws2 == null)
                {
                    SetStatus("●  Игра не отвечает", C_RED);
                    return false;
                }
                await _cdp.ConnectAsync(ws2);
                await Task.Delay(1500);
            }

            SetStatus("●  Подключено · инициализация…", C_GOLD);

            try
            {
                string br = await _cdp.EvalAsync(_bootstrap, true, 30000);
                Log("Инициализация: " + Short(br), C_MUTED);
            }
            catch (Exception e)
            {
                Log("Не удалось инициализировать модуль: " + e.Message, C_RED);
                SetStatus("●  Ошибка инициализации", C_RED);
                return false;
            }

            await RefreshResourcesFromGame();

            int scene = await GetScene();
            if (scene != 4)
            {
                Log("Игра на главном меню — загружаю последнее сохранение…", C_MUTED);
                if (await ClickContinue())
                {
                    Log("Сохранение загружается…", C_MUTED);
                    if (await WaitForWorldAndInit(60000))
                    {
                        scene = 4;
                        Log("Мир загружен.", C_GREEN);
                    }
                }
                else
                {
                    Log("Кнопка «Продолжить» не найдена — выберите сохранение вручную.", C_GOLD);
                }
            }

            if (scene == 4)
            {
                SetStatus("●  Подключено · мир загружен", C_GREEN);
                await RunTick(true);
            }
            else
            {
                SetStatus("●  Подключено · главное меню", C_GOLD);
            }
            return true;
        }

        async Task<int> GetScene()
        {
            try
            {
                string r = await _cdp.EvalAsync(
                    "(()=>{const s=window.__debug&&window.__debug.state;return JSON.stringify({scene:(s&&s.store&&s.store.scene)?s.store.scene.active:null});})()",
                    false, 5000);
                var d = _js.DeserializeObject(r) as Dictionary<string, object>;
                if (d != null && d.ContainsKey("scene") && d["scene"] != null)
                    return Convert.ToInt32(d["scene"]);
            }
            catch { }
            return -1;
        }

        async Task<bool> EnsureConnected()
        {
            if (_cdp.IsOpen)
            {
                try { await _cdp.EvalAsync("1", false, 2500); return true; }
                catch { ResetConnection(); }
            }
            string ws = FindPageWs();
            if (ws == null) return false;
            try
            {
                await _cdp.ConnectAsync(ws);
                await _cdp.EvalAsync("1", false, 3000);
                return true;
            }
            catch { ResetConnection(); return false; }
        }

        async Task<bool> ClickContinue()
        {
            const string js =
                "(()=>{const n=Array.from(document.querySelectorAll('div,button,span'));" +
                "let e=n.find(x=>x.children.length===0&&x.textContent.trim()==='Продолжить');" +
                "if(!e)e=n.find(x=>x.textContent.trim()==='Продолжить');" +
                "if(!e)return '0';" +
                "let c=e;for(let i=0;i<6&&c;i++){const k=typeof c.className==='string'?c.className:'';" +
                "if(c.tagName==='BUTTON'||/cursor-pointer|w-60/.test(k)){c.click();return '1';}c=c.parentElement;}" +
                "e.click();return '1';})()";
            for (int i = 0; i < 25; i++)
            {
                if (await EnsureConnected())
                {
                    try
                    {
                        string r = await _cdp.EvalAsync(js, false, 4000);
                        if (r == "1") { Log("Нажата кнопка «Продолжить».", C_MUTED); return true; }
                    }
                    catch { ResetConnection(); }
                }
                await Task.Delay(1000);
            }
            return false;
        }

        async Task<bool> WaitForWorldAndInit(int timeoutMs)
        {
            int waited = 0;
            bool inited = false;
            while (waited < timeoutMs)
            {
                if (await EnsureConnected())
                {
                    if (await GetScene() == 4)
                    {
                        if (!inited)
                        {
                            try
                            {
                                string br = await _cdp.EvalAsync(_bootstrap, true, 30000);
                                Log("Инициализация: " + Short(br), C_MUTED);
                                inited = true;
                            }
                            catch { }
                        }
                        if (inited) return true;
                    }
                }
                await Task.Delay(900);
                waited += 900;
            }
            return false;
        }

        bool LaunchGame()
        {
            if (_exePath == null || !File.Exists(_exePath))
            {
                using (var dlg = new OpenFileDialog())
                {
                    dlg.Title = "Укажите Sandustry.exe";
                    dlg.Filter = "Sandustry.exe|Sandustry.exe|Все файлы|*.*";
                    if (dlg.ShowDialog(this) != DialogResult.OK) return false;
                    _exePath = dlg.FileName;
                }
            }
            try
            {
                var psi = new ProcessStartInfo(_exePath, "--remote-debugging-port=" + DebugPort);
                psi.WorkingDirectory = Path.GetDirectoryName(_exePath);
                psi.UseShellExecute = true;
                Process.Start(psi);
                Log("Запущен: " + _exePath, C_MUTED);
                return true;
            }
            catch (Exception e)
            {
                Log("Не удалось запустить игру: " + e.Message, C_RED);
                return false;
            }
        }

        void CloseGame()
        {
            Process[] procs = Process.GetProcessesByName("Sandustry");
            foreach (Process p in procs)
            {
                try { if (p.MainWindowHandle != IntPtr.Zero) p.CloseMainWindow(); } catch { }
            }
            int waited = 0;
            while (waited < 12000 && AnyGameProcess())
            {
                Thread.Sleep(400);
                waited += 400;
            }
            if (AnyGameProcess())
            {
                foreach (Process p in Process.GetProcessesByName("Sandustry"))
                {
                    try { p.Kill(); } catch { }
                }
                Thread.Sleep(1200);
                Log("Игра не закрылась штатно — процесс завершён принудительно.", C_GOLD);
            }
            else
            {
                Log("Игра закрыта, сохранение записано.", C_MUTED);
            }
        }

        async Task<bool> Prepare()
        {
            try
            {
                if (!await EnsureConnected())
                {
                    Log("Игра не найдена. Нажмите «Переподключиться».", C_RED);
                    return false;
                }
                string ready = await _cdp.EvalAsync("window.__cheat&&window.__cheat.version===2?'1':'0'", false, 5000);
                if (ready != "1")
                {
                    string br = await _cdp.EvalAsync(_bootstrap, true, 30000);
                    Log("Инициализация: " + Short(br), C_MUTED);
                    var d = _js.DeserializeObject(br) as Dictionary<string, object>;
                    if (d != null && d.ContainsKey("ok") && !ToBool(d["ok"]))
                    {
                        Log("Модуль не готов: " + br, C_RED);
                        return false;
                    }
                }
                if (await GetScene() != 4)
                {
                    Log("Сначала загрузите мир: кнопка «Продолжить» (или запустите игру заново).", C_GOLD);
                    SetStatus("●  Подключено · главное меню", C_GOLD);
                    return false;
                }
                return true;
            }
            catch (Exception e)
            {
                Log("Подготовка: " + e.Message, C_RED);
                ResetConnection();
                return false;
            }
        }

        // ---------- действия ----------

        async Task RunGold()
        {
            if (_busy) return;
            _busy = true;
            try
            {
                if (!await Prepare()) return;
                string r = await _cdp.EvalAsync(_goldJs.Replace("%%COUNT%%", "1000"), false, 30000);
                Log("Золото: " + Short(r), ResultColor(r));
                SetStatus("●  Подключено · золото создано", C_GREEN);
            }
            catch (Exception e)
            {
                Log("Золото: ошибка — " + e.Message, C_RED);
                SetStatus("●  Ошибка", C_RED);
            }
            finally { _busy = false; }
        }

        async Task RunFlux()
        {
            if (_busy) return;
            _busy = true;
            try
            {
                if (!await Prepare()) return;
                string r = await _cdp.EvalAsync(_fluxJs.Replace("%%COUNT%%", "25"), false, 30000);
                Log("Поточник: " + Short(r), ResultColor(r));
                SetStatus("●  Подключено · поточник создан", C_GREEN);
            }
            catch (Exception e)
            {
                Log("Поточник: ошибка — " + e.Message, C_RED);
                SetStatus("●  Ошибка", C_RED);
            }
            finally { _busy = false; }
        }

        async Task RunSpawn()
        {
            if (_busy) return;
            var item = _cmbResource.SelectedItem as ResourceItem;
            if (item == null) { Log("Выберите ресурс в списке.", C_GOLD); return; }
            int count = (int)_numCount.Value;
            _busy = true;
            try
            {
                if (!await Prepare()) return;
                string js = _spawnJs.Replace("%%TYPE%%", item.Id.ToString()).Replace("%%COUNT%%", count.ToString());
                string r = await _cdp.EvalAsync(js, false, 30000);
                Log("Спавн «" + item.Name + "» ×" + count + ": " + Short(r), ResultColor(r));
                SetStatus("●  Подключено · " + item.Name + " создан", C_GREEN);
                SaveSettings();
            }
            catch (Exception e)
            {
                Log("Спавн: ошибка — " + e.Message, C_RED);
                SetStatus("●  Ошибка", C_RED);
            }
            finally { _busy = false; }
        }

        async Task RunTick(bool silent)
        {
            if (_busy) return;
            _busy = true;
            try
            {
                if (!await Prepare()) return;
                string js = _tickJs
                    .Replace("%%STAM%%", _chkStam.Checked ? "true" : "false")
                    .Replace("%%CLIP%%", _chkClip.Checked ? "true" : "false");
                string r = await _cdp.EvalAsync(js, false, 15000);
                if (!silent) Log("Игрок: " + Short(r), ResultColor(r));
                var d = _js.DeserializeObject(r) as Dictionary<string, object>;
                if (d != null)
                {
                    bool stam = d.ContainsKey("stamina") && ToBool(d["stamina"]);
                    bool clip = d.ContainsKey("noclip") && ToBool(d["noclip"]);
                    if (stam != _chkStam.Checked || clip != _chkClip.Checked)
                    {
                        _suppressChecks = true;
                        _chkStam.Checked = stam;
                        _chkClip.Checked = clip;
                        _suppressChecks = false;
                    }
                }
            }
            catch (Exception e)
            {
                if (!silent) Log("Игрок: ошибка — " + e.Message, C_RED);
            }
            finally { _busy = false; }
        }

        async Task PollStatus()
        {
            if (_polling || _busy) return;
            _polling = true;
            try
            {
                if (!await EnsureConnected())
                {
                    SetStatus("●  Не подключено (игра не найдена)", C_RED);
                    return;
                }
                string r = await _cdp.EvalAsync(
                    "(()=>{const c=window.__cheat,s=window.__debug&&window.__debug.state;return JSON.stringify({scene:(s&&s.store&&s.store.scene)?s.store.scene.active:null,cheat:!!(c&&c.ready&&c.version===2)});})()",
                    false, 2500);
                var d = _js.DeserializeObject(r) as Dictionary<string, object>;
                if (d != null)
                {
                    int scene = d.ContainsKey("scene") && d["scene"] != null ? Convert.ToInt32(d["scene"]) : -1;
                    bool cheat = d.ContainsKey("cheat") && ToBool(d["cheat"]);
                    if (scene == 4 && cheat) SetStatus("●  Подключено · мир загружен", C_GREEN);
                    else if (scene == 4) SetStatus("●  Подключено · инициализация…", C_GOLD);
                    else if (scene > 0) SetStatus("●  Подключено · главное меню", C_GOLD);
                }
            }
            catch { }
            finally { _polling = false; }
        }

        static Color ResultColor(string r)
        {
            var js = new JavaScriptSerializer();
            try
            {
                var d = js.DeserializeObject(r) as Dictionary<string, object>;
                if (d != null && d.ContainsKey("ok") && !ToBool(d["ok"])) return C_RED;
            }
            catch { }
            return C_TEXT;
        }

        static bool ToBool(object o)
        {
            if (o == null) return false;
            if (o is bool) return (bool)o;
            return Convert.ToString(o) == "true";
        }

        static string Short(string s)
        {
            if (s == null) return "(пусто)";
            return s.Length <= 260 ? s : s.Substring(0, 260) + "…";
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                UninstallKeyboardHook();
                if (_timer != null) _timer.Dispose();
                if (_cdp != null) _cdp.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
