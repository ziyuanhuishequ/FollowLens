// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace FollowLens
{
    internal sealed class SettingsForm : Form
    {
        private const int PageWidth = 560, PageHeight = 633;
        private static readonly Color Ink = Color.FromArgb(28, 48, 60);
        private static readonly Color Muted = Color.FromArgb(79, 101, 115);
        private static readonly Color Accent = Color.FromArgb(0, 115, 98);
        private static readonly Color Rule = Color.FromArgb(212, 224, 229);
        private static readonly Color Night = Color.FromArgb(18, 43, 56);
        private static readonly string[] Descriptions = {
            "中心保持原样，外围变暗。", "放大光标附近的内容，外围保持原样。", "放大光标附近的内容，同时压暗外围。"
        };

        private readonly AppContext app;
        private readonly Panel page = new Panel { BackColor = Color.White };
        private readonly Dictionary<Control, Rectangle> layout = new Dictionary<Control, Rectangle>();
        private readonly ToolTip tips = new ToolTip { InitialDelay = 350, AutoPopDelay = 9000 };
        private readonly RadioButton[] modes = new RadioButton[3];
        private readonly ComboBox shape, mouse;
        private readonly NumericUpDown width, height, zoom;
        private readonly TrackBar dim, feather, sharpness;
        private readonly Label title, summary, status, widthLabel, heightLabel, circleHeight, zoomLabel;
        private readonly Label dimLabel, dimValue, sharpLabel, sharpValue, featherValue;
        private readonly TextBox shortcut;
        private readonly CheckBox animate, recording, consume, wheel, startup;
        private bool startupLoaded;
        private readonly Button save, start;
        private Font normalFont, titleFont, boldFont;
        private float currentScale;
        private uint modifiers, key;
        private bool loading, changingScale;
        internal bool EditingStyle { get; private set; }
        private readonly Button effects;
        private RimStyle rim;

        public SettingsForm(AppContext context)
        {
            app = context;
            Text = "随鼠聚焦 · 设置";
            StartPosition = FormStartPosition.Manual;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            AutoScaleMode = AutoScaleMode.None;
            AutoScroll = true;
            BackColor = Color.White;
            ForeColor = Ink;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            SuspendLayout();
            page.SuspendLayout();
            Controls.Add(page);

            Panel header = Place(new Panel { BackColor = Night }, 0, 0, PageWidth, 79);
            title = Place(new Label { Text = "随鼠聚焦", ForeColor = Color.White,
                TextAlign = ContentAlignment.MiddleLeft }, 21, 8, 216, 35, header);
            summary = Place(new Label { ForeColor = Color.FromArgb(191, 219, 222),
                TextAlign = ContentAlignment.MiddleLeft }, 23, 43, 389, 24, header);
            Place(new Label { Text = "单文件版  1.4", ForeColor = Color.FromArgb(119, 231, 208),
                TextAlign = ContentAlignment.MiddleRight }, 415, 14, 122, 24, header);
            Place(new Label { Text = "Esc  关闭效果", ForeColor = Color.FromArgb(191, 219, 222),
                TextAlign = ContentAlignment.MiddleRight }, 415, 43, 122, 24, header);

            string[] names = { "聚焦遮罩", "局部放大", "聚焦并放大" };
            for (int i = 0; i < modes.Length; i++)
            {
                RadioButton option = Place(new RadioButton { Appearance = Appearance.Button,
                    Text = names[i], AccessibleName = names[i], FlatStyle = FlatStyle.Flat,
                    TextAlign = ContentAlignment.MiddleCenter, Cursor = Cursors.Hand,
                    UseVisualStyleBackColor = false }, 24 + i * 174, 96, 164, 36);
                option.FlatAppearance.CheckedBackColor = Color.FromArgb(226, 248, 242);
                option.FlatAppearance.MouseOverBackColor = Color.FromArgb(235, 249, 246);
                option.FlatAppearance.MouseDownBackColor = Color.FromArgb(215, 243, 237);
                option.CheckedChanged += delegate { if (option.Checked) UpdateEnabled(); };
                tips.SetToolTip(option, Descriptions[i]);
                modes[i] = option;
            }
            Caption("区域形状", 24, 145, 133);
            shape = Choose("区域形状", 24, 170, 133, "圆形", "椭圆", "圆角矩形", "矩形");
            widthLabel = Caption("直径 (px)", 172, 145, 111);
            width = Number("宽度或直径", 172, 111, 100, 1600, 20);
            heightLabel = Caption("高度 (px)", 298, 145, 111);
            height = Number("高度", 298, 111, 100, 1200, 20);
            circleHeight = Place(new Label { BackColor = Color.FromArgb(244, 248, 250),
                ForeColor = Muted, TextAlign = ContentAlignment.MiddleCenter }, 298, 170, 111, 25);
            zoomLabel = Caption("放大倍率 (×)", 424, 145, 112);
            zoom = Number("放大倍率", 424, 112, 1, 5, .05m);
            zoom.DecimalPlaces = 2;
            tips.SetToolTip(zoom, "支持 1 至 5 倍。阅读小字时可先试 2 倍。");
            sharpLabel = Caption("放大锐度", 24, 207, 84);
            sharpness = Slider("放大锐度", 207, 0, 100, 5);
            sharpValue = Reading(207);
            tips.SetToolTip(sharpness, "提高数值可突出文字轮廓。调到 0 可关闭锐化。");
            Caption("边缘虚化", 24, 244, 84);
            feather = Slider("边缘虚化", 244, 0, 64, 4);
            featherValue = Reading(244);
            tips.SetToolTip(feather, "调节放大图像与原画面的过渡宽度，中心保持清晰。录屏兼容模式会保留柔和圆环边缘。");
            dimLabel = Caption("外围暗度", 24, 281, 84);
            dim = Slider("外围暗度", 281, 10, 90, 5);
            dimValue = Reading(281);
            animate = Tick("开关时淡入淡出", 24, 318, 229);
            recording = Tick("录屏兼容模式", 288, 318, 248);
            tips.SetToolTip(animate, "动画仅在开启和关闭时播放，移动时直接跟随光标。");
            tips.SetToolTip(recording, "录屏时若看不到效果，请勾选此项。使用 Windows 放大组件，保留柔和圆环边缘，关闭锐化。");

            Place(new Panel { BackColor = Rule }, 24, 357, 512, 1);
            Caption("键盘开关", 24, 370, 242);
            shortcut = Place(new TextBox { AccessibleName = "键盘开关", ReadOnly = true,
                BackColor = Color.White, ShortcutsEnabled = false, TextAlign = HorizontalAlignment.Center },
                24, 396, 248, 26);
            Caption("单击输入框，再按新的组合键", 24, 425, 251).ForeColor = Muted;
            Caption("鼠标侧键", 288, 370, 248);
            mouse = Choose("鼠标侧键", 288, 396, 248, "不使用侧键", "侧键 1  ·  后退  (XButton1)", "侧键 2  ·  前进  (XButton2)");
            consume = Tick("屏蔽该键原来的前进或后退操作", 288, 425, 250);
            wheel = Tick("Ctrl + 滚轮调整区域大小，Ctrl + Shift + 滚轮调整倍率", 24, 457, 512);
            tips.SetToolTip(wheel, "仅在效果开启时接管这两个滚轮组合。");

            startup = Tick("开机启动（登录 Windows 后自动进入托盘）", 24, 489, 512);
            tips.SetToolTip(startup, "只对当前用户生效。移动程序后，请重新勾选并保存。");

            Panel footer = Place(new Panel { BackColor = Color.FromArgb(244, 248, 250) }, 0, 529, PageWidth, 104);
            status = Place(new Label { TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Muted, AutoEllipsis = true }, 23, 9, 514, 25, footer);
            Button quit = ActionButton("退出程序", 24, 108, footer);
            quit.FlatAppearance.BorderSize = 0;
            quit.BackColor = footer.BackColor;
            quit.ForeColor = Muted;
            effects = ActionButton("边框与光效", 136, 109, footer);
            effects.ForeColor = Accent;
            effects.Click += delegate
            {
                EditingStyle = true;
                try
                {
                    using (var editor = new EffectsForm(rim, shape.SelectedIndex, currentScale))
                    {
                        if (editor.ShowDialog(this) != DialogResult.OK) return;
                        rim = editor.StyleValue;
                        Settings value = app.Current;
                        value.Rim = rim;
                        if (app.Apply(value)) Notice("边框与光效已保存。按快捷键或点“保存并开启”查看效果。", false);
                    }
                }
                finally { EditingStyle = false; }
            };
            save = ActionButton("保存设置", 253, 123, footer);
            start = ActionButton("保存并开启", 388, 148, footer);
            start.BackColor = Accent;
            start.ForeColor = Color.White;
            start.FlatAppearance.BorderSize = 0;
            start.FlatAppearance.MouseOverBackColor = Color.FromArgb(0, 132, 112);
            start.FlatAppearance.MouseDownBackColor = Color.FromArgb(0, 97, 83);
            quit.Click += delegate { Application.ExitThread(); };
            save.Click += delegate { if (ApplyPending()) Notice("设置已应用。关闭窗口后可用快捷键开关效果。", false); };
            start.Click += delegate { if (ApplyPending()) { Hide(); app.Toggle(); } };
            shape.SelectedIndexChanged += delegate { UpdateEnabled(); };
            mouse.SelectedIndexChanged += delegate { UpdateEnabled(); };
            recording.CheckedChanged += delegate { UpdateEnabled(); };
            width.ValueChanged += delegate { if (!loading) circleHeight.Text = width.Value.ToString("0"); };
            dim.ValueChanged += delegate { UpdateReadings(); };
            sharpness.ValueChanged += delegate { UpdateReadings(); };
            feather.ValueChanged += delegate { UpdateReadings(); };
            shortcut.PreviewKeyDown += delegate(object sender, PreviewKeyDownEventArgs e)
                { if (e.KeyCode != Keys.Tab) e.IsInputKey = true; };
            shortcut.KeyDown += CaptureShortcut;
            FormClosing += delegate(object sender, FormClosingEventArgs e)
                { if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); } };
            page.ResumeLayout(false);
            ResumeLayout(false);
            LoadCurrent();
            Rectangle workArea = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = workArea.Location;
            using (Graphics g = CreateGraphics()) Fit(g.DpiX, workArea, true);
        }

        private T Place<T>(T element, int x, int y, int w, int h, Control parent = null) where T : Control
        {
            layout.Add(element, new Rectangle(x, y, w, h));
            (parent ?? page).Controls.Add(element);
            return element;
        }
        private Label Caption(string text, int x, int y, int w)
        {
            return Place(new Label { Text = text, TextAlign = ContentAlignment.MiddleLeft }, x, y, w, 23);
        }
        private Label Reading(int y)
        {
            return Place(new Label { TextAlign = ContentAlignment.MiddleRight, ForeColor = Accent }, 461, y, 76, 23);
        }
        private ComboBox Choose(string name, int x, int y, int w, params string[] options)
        {
            ComboBox c = Place(new ComboBox { AccessibleName = name,
                DropDownStyle = ComboBoxStyle.DropDownList }, x, y, w, 26);
            c.Items.AddRange(options);
            return c;
        }
        private NumericUpDown Number(string name, int x, int w, int min, int max, decimal step)
        {
            return Place(new NumericUpDown { AccessibleName = name, Minimum = min,
                Maximum = max, Increment = step, TextAlign = HorizontalAlignment.Center }, x, 170, w, 26);
        }
        private TrackBar Slider(string name, int y, int min, int max, int step)
        {
            return Place(new TrackBar { AccessibleName = name, AutoSize = false, TickStyle = TickStyle.None,
                Minimum = min, Maximum = max, SmallChange = 1, LargeChange = step }, 112, y - 1, 345, 32);
        }
        private CheckBox Tick(string text, int x, int y, int w)
        {
            return Place(new CheckBox { Text = text, Cursor = Cursors.Hand }, x, y, w, 25);
        }
        private Button ActionButton(string text, int x, int w, Control parent)
        {
            Button b = Place(new Button { Text = text, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
                BackColor = Color.White }, x, 47, w, 38, parent);
            b.FlatAppearance.BorderColor = Rule;
            return b;
        }

        // Scale from the original dimensions on each monitor change. This also works
        // with the framework compiler when no WinForms .config file is deployed.
        private void Fit(float dpi, Rectangle area, bool center)
        {
            if (changingScale || IsDisposed) return;
            changingScale = true;
            SuspendLayout();
            page.SuspendLayout();
            try
            {
                float scale = Math.Max(1, dpi / 96f);
                Func<int, int> px = delegate(int n) { return (int)Math.Round(n * scale); };
                if (scale != currentScale)
                {
                    Font old = normalFont, oldTitle = titleFont, oldBold = boldFont;
                    normalFont = new Font("Microsoft YaHei UI", 13 * scale, FontStyle.Regular, GraphicsUnit.Pixel);
                    titleFont = new Font(normalFont.FontFamily, 23 * scale, FontStyle.Bold, GraphicsUnit.Pixel);
                    boldFont = new Font(normalFont, FontStyle.Bold);
                    Font = normalFont;
                    title.Font = titleFont;
                    start.Font = sharpValue.Font = dimValue.Font = featherValue.Font = boldFont;
                    currentScale = scale;
                    if (old != null) { old.Dispose(); oldTitle.Dispose(); oldBold.Dispose(); }
                }
                AutoScrollPosition = Point.Empty;
                page.Bounds = new Rectangle(0, 0, px(PageWidth), px(PageHeight));
                foreach (KeyValuePair<Control, Rectangle> entry in layout)
                {
                    Rectangle r = entry.Value;
                    entry.Key.SetBounds(px(r.X), px(r.Y), px(r.Width), px(r.Height));
                }
                int maxWidth = Math.Max(100, area.Width - px(36));
                int maxHeight = Math.Max(100, area.Height - px(65));
                ClientSize = new Size(Math.Min(maxWidth, page.Width + (page.Height > maxHeight ? px(18) : 0)),
                    Math.Min(maxHeight, page.Height + (page.Width > maxWidth ? px(18) : 0)));
                if (center) Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + (area.Height - Height) / 2);
            }
            finally
            {
                page.ResumeLayout(true);
                ResumeLayout(true);
                changingScale = false;
            }
        }
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x02E0 && start != null && !changingScale && !IsDisposed)
                Fit((int)(m.WParam.ToInt64() & 65535), Screen.FromHandle(Handle).WorkingArea, false);
        }
        private int Mode { get { return modes[0].Checked ? 0 : modes[1].Checked ? 1 : 2; } }
        public void LoadCurrent()
        {
            loading = true;
            Settings s = app.Current;
            rim = s.Rim;
            modes[s.Mode].Checked = true;
            shape.SelectedIndex = s.Shape;
            width.Value = s.Width;
            height.Value = s.Height;
            zoom.Value = (decimal)s.Zoom;
            dim.Value = s.Dim;
            feather.Value = s.Feather;
            sharpness.Value = s.Sharpness;
            animate.Checked = s.Animate;
            recording.Checked = s.Recording;
            mouse.SelectedIndex = s.MouseButton;
            consume.Checked = s.ConsumeMouse;
            wheel.Checked = s.WheelAdjust;
            try
            {
                startup.Checked = startupLoaded = LoginStart.Enabled();
                startup.Enabled = true;
            }
            catch (Exception ex)
            {
                startup.Enabled = false;
                tips.SetToolTip(startup, "无法读取开机启动项。" + ex.Message);
            }
            modifiers = s.Modifiers;
            key = s.Key;
            shortcut.Text = Settings.KeyName(modifiers, key);
            loading = false;
            UpdateEnabled();
            RefreshStatus();
        }
        private void UpdateEnabled()
        {
            if (loading || recording == null) return;
            for (int i = 0; i < modes.Length; i++)
            {
                bool selected = modes[i].Checked;
                modes[i].ForeColor = selected ? Accent : Muted;
                modes[i].FlatAppearance.BorderColor = selected ? Accent : Rule;
            }
            summary.Text = recording.Checked && Mode != 0
                ? "使用 Windows 放大组件，保留柔和圆环，方便录屏。" : Descriptions[Mode];
            bool circle = shape.SelectedIndex == 0;
            widthLabel.Text = circle ? "直径 (px)" : "宽度 (px)";
            height.Visible = height.Enabled = !circle;
            heightLabel.Text = circle ? "高度同直径" : "高度 (px)";
            heightLabel.Enabled = !circle;
            circleHeight.Visible = circle;
            circleHeight.Text = width.Value.ToString("0");
            zoom.Enabled = zoomLabel.Enabled = Mode != 0;
            dim.Enabled = dimLabel.Enabled = dimValue.Enabled = Mode != 1;
            sharpness.Enabled = sharpLabel.Enabled = sharpValue.Enabled = Mode != 0 && !recording.Checked;
            consume.Enabled = mouse.SelectedIndex > 0;
            UpdateReadings();
        }
        private void UpdateReadings()
        {
            if (loading) return;
            dimValue.Text = dim.Enabled ? dim.Value + "%" : "—";
            sharpValue.Text = !sharpness.Enabled ? "—" : sharpness.Value == 0 ? "关闭" : sharpness.Value + "%";
            featherValue.Text = feather.Value == 0 ? "关闭" : feather.Value + " px";
        }
        private void Notice(string text, bool warning)
        {
            status.ForeColor = warning ? Color.FromArgb(163, 68, 15) : Muted;
            status.Text = text;
        }
        public void RefreshStatus()
        {
            bool conflict = app.ShortcutStatus.Contains("冲突");
            Notice(conflict ? app.ShortcutStatus :
                (app.Active ? "效果已开启" : "效果已关闭") + "   ·   关闭窗口后常驻托盘，双击托盘图标可返回设置。", conflict);
        }
        private void CaptureShortcut(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Tab) return;
            e.Handled = e.SuppressKeyPress = true;
            if (e.KeyCode == Keys.ControlKey || e.KeyCode == Keys.Menu || e.KeyCode == Keys.ShiftKey) return;
            if (e.KeyCode == Keys.Escape) { Notice("Esc 用于关闭效果，请选择其他快捷键。", true); return; }
            if (!Settings.ValidKey((uint)e.KeyCode)) return;
            uint mods = (uint)((e.Control ? 2 : 0) | (e.Alt ? 1 : 0) | (e.Shift ? 4 : 0));
            if (mods == 0 && (e.KeyCode < Keys.F1 || e.KeyCode > Keys.F24))
            {
                Notice("请配合 Ctrl、Alt 或 Shift 使用，或单独按 F1 至 F24。", true);
                return;
            }
            modifiers = mods;
            key = (uint)e.KeyCode;
            shortcut.Text = Settings.KeyName(modifiers, key);
            Notice("保存后即可使用新的快捷键。", false);
        }
        public bool ApplyPending()
        {
            Validate();
            Settings s = app.Current;
            s.Rim = rim;
            s.Mode = Mode;
            s.Shape = shape.SelectedIndex;
            s.Width = (int)width.Value;
            s.Height = (int)height.Value;
            s.Zoom = (float)zoom.Value;
            s.Dim = dim.Value;
            s.Feather = feather.Value;
            s.Sharpness = sharpness.Value;
            s.Animate = animate.Checked;
            s.Recording = recording.Checked;
            s.MouseButton = mouse.SelectedIndex;
            s.ConsumeMouse = consume.Checked;
            s.WheelAdjust = wheel.Checked;
            s.Modifiers = modifiers;
            s.Key = key;
            if (!app.Apply(s)) return false;
            if (startup.Enabled && startup.Checked != startupLoaded)
            {
                try
                {
                    LoginStart.Set(startup.Checked);
                    startupLoaded = startup.Checked;
                }
                catch (Exception ex)
                {
                    startup.Checked = startupLoaded;
                    MessageBox.Show(this, "其他设置已应用，但开机启动修改失败。\r\n" + ex.Message,
                        "随鼠聚焦", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }
            }
            return true;
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) tips.Dispose();
            base.Dispose(disposing);
            if (disposing && normalFont != null)
            {
                normalFont.Dispose();
                titleFont.Dispose();
                boldFont.Dispose();
                normalFont = null;
            }
        }
    }
}
