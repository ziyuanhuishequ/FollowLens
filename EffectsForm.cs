// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace FollowLens
{
    internal sealed class EffectsForm : Form
    {
        private readonly Panel page = new Panel();
        private readonly PictureBox preview;
        private readonly Button[] swatches = new Button[2], presets = new Button[6];
        private readonly TextBox[] codes = new TextBox[2];
        private readonly TrackBar[] sliders = new TrackBar[5];
        private readonly Label[] values = new Label[5];
        private readonly Label hint;
        private readonly Button save, background;
        private readonly float scale;
        private readonly int shape;
        private bool loading, light;
        private static readonly Color Ink = Color.FromArgb(28,48,60), Accent = Color.FromArgb(0,115,98),
            Border = Color.FromArgb(207,221,227), Muted = Color.FromArgb(79,101,115);
        internal RimStyle StyleValue { get; private set; }

        private int Px(int n) { return (int)Math.Round(scale * n); }
        private T Add<T>(T item, int x, int y, int w, int h) where T: Control
        {
            item.SetBounds(Px(x), Px(y), Px(w), Px(h));
            page.Controls.Add(item);
            return item;
        }
        private Button Action(string text, int x, int y, int w, int h)
        {
            Button b = Add(new Button { Text = text, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
                BackColor = Color.White, UseVisualStyleBackColor = false }, x,y,w,h);
            b.FlatAppearance.BorderColor = Border;
            return b;
        }
        private Label Caption(string text, int x, int y, int w)
        {
            return Add(new Label { Text = text, TextAlign = ContentAlignment.MiddleLeft }, x,y,w,26);
        }

        public EffectsForm(RimStyle style, int shape, float scale)
        {
            this.scale = Math.Max(1, scale);
            this.shape = shape;
            AutoScaleMode = AutoScaleMode.None;
            Text = "边框与光效";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = MaximizeBox = ShowInTaskbar = ShowIcon = false;
            BackColor = Color.White; ForeColor = Ink;
            Font = new Font("Microsoft YaHei UI", 13 * this.scale, FontStyle.Regular, GraphicsUnit.Pixel);
            AutoScroll = true;
            Size area = Screen.FromPoint(Cursor.Position).WorkingArea.Size;
            page.Size = new Size(Px(544), Px(628));
            ClientSize = new Size(Math.Min(area.Width - 40, page.Width + (page.Height > area.Height - 85 ? Px(20) : 0)),
                Math.Min(area.Height - 85, page.Height));
            Controls.Add(page);
            preview = Add(new PictureBox { SizeMode = PictureBoxSizeMode.StretchImage },0,0,544,204);
            background = Action("浅色背景", 437, 14, 90, 30);
            background.Parent = preview;
            background.BringToFront();
            background.Click += delegate { light = !light; RefreshPreview(); };
            string[] names = { "薄荷绿", "冰蓝荧光", "紫粉霓虹", "琥珀金", "白色细线", "无边框" };
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                presets[i] = Action(names[i], 17 + i * 86, 219, 80, 34);
                presets[i].Click += delegate { LoadStyle(RimStyle.Presets[index]); };
            }
            for (int i = 0; i < 2; i++)
            {
                int index = i, x = 20 + i * 264;
                string name = i == 0 ? "边框颜色" : "光晕颜色";
                Caption(name,x,272,75);
                swatches[i] = Action("", x + 76, 270, 58, 29);
                swatches[i].AccessibleName = "选择" + name;
                swatches[i].Click += delegate
                {
                    using (var dialog = new ColorDialog { FullOpen = true, AnyColor = true, Color = swatches[index].BackColor })
                        if (dialog.ShowDialog(this) == DialogResult.OK)
                            codes[index].Text = Hex(dialog.Color.ToArgb() & 0xffffff);
                };
                codes[i] = Add(new TextBox { AccessibleName = name, TextAlign = HorizontalAlignment.Center,
                    CharacterCasing = CharacterCasing.Upper }, x + 143, 272, 96, 27);
                codes[i].TextChanged += delegate { ReadControls(); };
            }
            hint = Caption("",20,303,506);
            string[] titles = { "边框粗细", "边框不透明度", "光晕范围", "光晕强度", "荧光亮度" };
            int[] limits = {12,100,64,100,100};
            for (int i = 0; i < 5; i++)
            {
                int y = 337 + i * 39;
                Caption(titles[i],20,y,102);
                sliders[i] = Add(new TrackBar { AccessibleName = titles[i], AutoSize = false, TickStyle = TickStyle.None,
                    Minimum = 0, Maximum = limits[i], SmallChange = 1, LargeChange = i == 0 ? 1 : 5 }, 122,y,331,32);
                values[i] = Caption("",455,y,68);
                values[i].TextAlign = ContentAlignment.MiddleRight;
                values[i].ForeColor = Accent;
                sliders[i].ValueChanged += delegate { ReadControls(); };
            }
            Caption("粗细设为 0 可只留光晕。荧光亮度控制边框中心的高光。",20,531,506).ForeColor = Muted;
            Add(new Panel { BackColor = Border },20,564,504,1);
            Action("恢复默认",20,578,94,36).Click += delegate { LoadStyle(RimStyle.Presets[0]); };
            Button cancel = Action("取消",286,578,95,36);
            cancel.DialogResult = DialogResult.Cancel;
            save = Action("保存光效",392,578,132,36);
            save.FlatAppearance.BorderSize = 0;
            save.BackColor = Accent;
            save.ForeColor = Color.White;
            save.DialogResult = DialogResult.OK;
            CancelButton = cancel;
            AcceptButton = save;
            LoadStyle(style);
        }

        private static string Hex(int value) { return "#" + value.ToString("X6"); }
        private void LoadStyle(RimStyle value)
        {
            loading = true;
            codes[0].Text = Hex(value.Line); codes[1].Text = Hex(value.Halo);
            int[] data = { value.Width, value.Opacity, value.Radius, value.Strength, value.Neon };
            for (int i = 0; i < data.Length; i++) sliders[i].Value = data[i];
            loading = false;
            ReadControls();
        }
        private void ReadControls()
        {
            if (loading) return;
            int line, halo;
            bool validLine = RimStyle.ParseColor(codes[0].Text, out line);
            bool validHalo = RimStyle.ParseColor(codes[1].Text, out halo);
            codes[0].ForeColor = validLine ? Ink : Color.Firebrick;
            codes[1].ForeColor = validHalo ? Ink : Color.Firebrick;
            save.Enabled = validLine && validHalo;
            hint.ForeColor = save.Enabled ? Muted : Color.Firebrick;
            hint.Text = save.Enabled ? "点击色块选色，或直接输入六位色值，如 #5B8CFF。" : "请输入六位十六进制颜色，例如 #5B8CFF。";
            for (int i = 0; i < 5; i++)
                values[i].Text = sliders[i].Value + (i == 0 || i == 2 ? " px" : "%");
            if (!save.Enabled) return;
            swatches[0].BackColor = Color.FromArgb(255,Color.FromArgb(line));
            swatches[1].BackColor = Color.FromArgb(255,Color.FromArgb(halo));
            StyleValue = new RimStyle(line,halo,sliders[0].Value,sliders[1].Value,sliders[2].Value,
                sliders[3].Value,sliders[4].Value);
            for (int i = 0; i < presets.Length; i++)
            {
                bool selected = StyleValue.Same(RimStyle.Presets[i]);
                presets[i].BackColor = selected ? Color.FromArgb(226,248,242) : Color.White;
                presets[i].FlatAppearance.BorderColor = selected ? Accent : Border;
                presets[i].ForeColor = selected ? Accent : Ink;
            }
            RefreshPreview();
        }

        private unsafe void RefreshPreview()
        {
            background.Text = light ? "深色背景" : "浅色背景";
            Color bg = light ? Color.FromArgb(238,244,248) : Color.FromArgb(15,31,49);
            Color fg = light ? Ink : Color.White;
            background.BackColor = bg; background.ForeColor = fg;
            background.FlatAppearance.BorderColor = light ? Border : Muted;
            int h = Math.Min(128, 196 - 2 * (StyleValue.Strength == 0 ? 0 : StyleValue.Radius + StyleValue.Width / 2));
            Settings settings = new Settings { Mode = 0, Shape = shape, Width = shape == 0 ? h : h + 80,
                Height = h, Dim = 0, Feather = 0, Rim = StyleValue };
            Rectangle rect = new Rectangle(0,0,544,204);
            Bitmap next = new Bitmap(rect.Width, rect.Height);
            using (var layer = new Bitmap(rect.Width, rect.Height, PixelFormat.Format32bppPArgb))
            using (Graphics g = Graphics.FromImage(next))
            using (Font font = new Font("Microsoft YaHei UI",13, GraphicsUnit.Pixel))
            using (Brush ink = new SolidBrush(fg))
            using (Pen grid = new Pen(Color.FromArgb(12,fg)))
            {
                BitmapData bits = layer.LockBits(rect,ImageLockMode.WriteOnly,layer.PixelFormat);
                try { Raster.Render((uint*)bits.Scan0, bits.Stride/4, rect,rect,settings,new Point(272,102),1,null,false); }
                finally { layer.UnlockBits(bits); }
                g.Clear(bg);
                for (int x = 2; x < rect.Width; x += 24) g.DrawLine(grid,x,0,x,rect.Height);
                for (int y = 6; y < rect.Height; y += 24) g.DrawLine(grid,0,y,rect.Width,y);
                g.DrawString("实时预览",font,ink,17,20);
                g.DrawImageUnscaled(layer,0,0);
                using (var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString("Aa",font,ink,272,102,fmt);
            }
            Image old = preview.Image;
            preview.Image = next;
            if (old != null) old.Dispose();
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing && preview != null && preview.Image != null)
            {
                preview.Image.Dispose(); preview.Image = null;
            }
            base.Dispose(disposing);
        }
    }
}
