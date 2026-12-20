// Glupschaugen – zwei Wackelaugen, die dich und deine Maus nie aus den Augen lassen.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

static class Program
{
    public static readonly List<Eyes> All = new List<Eyes>();
    public static NotifyIcon Tray;

    [STAThread]
    static void Main()
    {
        UI.Init();
        string[] args = Environment.GetCommandLineArgs();
        int snap = Array.IndexOf(args, "--snapshot");
        if (snap > 0) { Eyes.Snapshot(args[snap + 1], args.Length > snap + 2); return; }
        Tray = new NotifyIcon { Icon = UI.AppIcon(), Text = "Glupschaugen", Visible = !UI.Test };
        Tray.ContextMenuStrip = Menu(null);
        Spawn(1f);
        if (!UI.Test) Tray.ShowBalloonTip(3500, "Glupschaugen", "Zieh die Augen, wohin du willst. Rechtsklick drauf für mehr.", ToolTipIcon.Info);
        Application.Run();
    }

    public static void Spawn(float size)
    {
        Eyes e = new Eyes(size);
        All.Add(e);
        e.Show();
    }

    public static ContextMenuStrip Menu(Eyes e)
    {
        ContextMenuStrip m = new ContextMenuStrip { Font = UI.F(10, false), ShowImageMargin = false };
        if (e != null)
        {
            m.Items.Add("Klein", null, delegate { e.SetScale(0.6f); });
            m.Items.Add("Mittel", null, delegate { e.SetScale(1f); });
            m.Items.Add("Riesig", null, delegate { e.SetScale(1.8f); });
            ToolStripMenuItem cross = new ToolStripMenuItem("Schielen") { CheckOnClick = true };
            cross.CheckedChanged += delegate { e.CrossEyed = cross.Checked; };
            m.Items.Add(cross);
            m.Items.Add("Augen rollen", null, delegate { e.Roll(); });
            m.Items.Add("Diese Augen schließen", null, delegate { e.Close(); });
            m.Items.Add(new ToolStripSeparator());
        }
        m.Items.Add("Noch ein Paar Augen", null, delegate { Spawn(1f); });
        m.Items.Add("Alle beenden", null, delegate { Quit(); });
        return m;
    }

    public static void Quit()
    {
        Tray.Visible = false;
        foreach (Eyes e in All.ToArray()) e.Close();
        Application.Exit();
    }
}

class Eyes : LayeredForm
{
    static readonly Random R = new Random();
    float scale, wx, wy, lastWx, lastWy, wvx, wvy;
    readonly PointF[] pupil = new PointF[2], vel = new PointF[2];
    int blink, rollTicks, ouchTicks, ouchEye;
    bool dragging;
    Point dragOff;
    public bool CrossEyed;
    readonly Timer timer = new Timer { Interval = 16 };

    int D { get { return (int)(UI.P(74) * scale); } }
    int Gap { get { return (int)(UI.P(6) * scale); } }
    int Pad { get { return (int)(UI.P(10) * scale); } }
    int W { get { return D * 2 + Gap + Pad * 2; } }
    int H { get { return D + Pad * 2; } }

    public Eyes(float size)
    {
        scale = size;
        Rectangle wa = Screen.PrimaryScreen.WorkingArea;
        wx = wa.Left + wa.Width / 2 - W / 2 + (Program.All.Count * UI.P(60)) % Math.Max(1, wa.Width / 2);
        wy = wa.Top + UI.P(8) + Program.All.Count * UI.P(30);
        lastWx = wx; lastWy = wy;
        Size = new Size(W, H);
        ContextMenuStrip = Program.Menu(this);
        timer.Tick += delegate { Step(); Render(); };
        timer.Start();
    }

    public void SetScale(float s) { float cx = wx + W / 2f, cy = wy + H / 2f; scale = s; wx = cx - W / 2f; wy = cy - H / 2f; lastWx = wx; lastWy = wy; }
    public void Roll() { rollTicks = 110; }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        dragging = true; dragOff = e.Location;
    }

    protected override void OnMouseUp(MouseEventArgs e) { dragging = false; }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left || Math.Abs(wvx) + Math.Abs(wvy) > 2) return;
        // Ins Auge gepikst
        ouchEye = e.X < W / 2 ? 0 : 1;
        ouchTicks = 50;
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e) { Roll(); }

    void Step()
    {
        if (dragging) { Point c = Cursor.Position; wx = c.X - dragOff.X; wy = c.Y - dragOff.Y; }
        wvx = wx - lastWx; wvy = wy - lastWy;
        float ax = wvx, ay = wvy;
        lastWx = wx; lastWy = wy;
        if (blink > 0) blink--; else if (R.Next(260) == 0) blink = 12;
        if (rollTicks > 0) rollTicks--;
        if (ouchTicks > 0) ouchTicks--;

        float r = D / 2f, pr = r * 0.48f, max = r - pr - r * 0.06f;
        Point m = Cursor.Position;
        for (int i = 0; i < 2; i++)
        {
            float ex = wx + Pad + r + i * (D + Gap), ey = wy + Pad + r;
            PointF target;
            if (rollTicks > 0)
            {
                double a = (110 - rollTicks) * 0.12 - Math.PI / 2;
                target = new PointF((float)Math.Cos(a) * max, (float)Math.Sin(a) * max);
            }
            else if (CrossEyed) target = new PointF(i == 0 ? max * 0.85f : -max * 0.85f, max * 0.1f);
            else
            {
                float dx = m.X - ex, dy = m.Y - ey, len = (float)Math.Sqrt(dx * dx + dy * dy);
                float k = Math.Min(1f, len / (r * 4));
                target = len < 1 ? PointF.Empty : new PointF(dx / len * max * k, dy / len * max * k);
            }
            // Feder mit wenig Dämpfung: so wackeln echte Wackelaugen.
            vel[i].X += (target.X - pupil[i].X) * 0.09f - ax * 0.35f;
            vel[i].Y += (target.Y - pupil[i].Y) * 0.09f - ay * 0.35f + 0.15f * UI.S;
            vel[i].X *= 0.86f; vel[i].Y *= 0.86f;
            pupil[i].X += vel[i].X; pupil[i].Y += vel[i].Y;
            float d = (float)Math.Sqrt(pupil[i].X * pupil[i].X + pupil[i].Y * pupil[i].Y);
            if (d > max)
            {
                float nx = pupil[i].X / d, ny = pupil[i].Y / d;
                pupil[i] = new PointF(nx * max, ny * max);
                float dot = vel[i].X * nx + vel[i].Y * ny;
                if (dot > 0) { vel[i].X -= 1.6f * dot * nx; vel[i].Y -= 1.6f * dot * ny; }
            }
        }
    }

    void Render()
    {
        if (IsDisposed) return;
        Graphics g = BeginFrame(W, H);
        UI.Hq(g);
        for (int i = 0; i < 2; i++)
        {
            float lid = blink > 0 ? (float)Math.Sin(blink / 12f * Math.PI) : ouchTicks > 0 && ouchEye == i ? 1f : 0f;
            DrawEye(g, Pad + D / 2f + i * (D + Gap), Pad + D / 2f, D / 2f, pupil[i], lid);
        }
        if (ouchTicks > 0)
            using (Font f = UI.F(9 * scale, true)) UI.Centered(g, "Au!", f, Color.White, new RectangleF(0, 0, W, Pad * 2));
        EndFrame(g, (int)wx, (int)wy);
    }

    static void DrawEye(Graphics g, float cx, float cy, float r, PointF p, float lid)
    {
        RectangleF eye = new RectangleF(cx - r, cy - r, r * 2, r * 2);
        using (SolidBrush sh = new SolidBrush(Color.FromArgb(70, 0, 0, 0))) g.FillEllipse(sh, eye.X + r * 0.05f, eye.Y + r * 0.1f, eye.Width, eye.Height);
        using (GraphicsPath gp = new GraphicsPath())
        {
            gp.AddEllipse(eye);
            using (PathGradientBrush pg = new PathGradientBrush(gp) { CenterColor = Color.White, SurroundColors = new[] { Color.FromArgb(214, 218, 226) }, CenterPoint = new PointF(cx - r * 0.25f, cy - r * 0.3f) })
                g.FillPath(pg, gp);
        }
        using (Pen ring = new Pen(Color.FromArgb(40, 40, 48), Math.Max(1.5f, r * 0.06f))) g.DrawEllipse(ring, eye);
        float pr = r * 0.48f;
        using (SolidBrush pb = new SolidBrush(Color.FromArgb(18, 18, 22))) g.FillEllipse(pb, cx + p.X - pr, cy + p.Y - pr, pr * 2, pr * 2);
        // Plastikglanz
        using (SolidBrush shine = new SolidBrush(Color.FromArgb(200, 255, 255, 255))) g.FillEllipse(shine, cx - r * 0.55f, cy - r * 0.62f, r * 0.32f, r * 0.24f);
        using (Pen arc = new Pen(Color.FromArgb(120, 255, 255, 255), r * 0.07f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawArc(arc, cx - r * 0.78f, cy - r * 0.78f, r * 1.56f, r * 1.56f, 200, 50);
        if (lid > 0.01f)
        {
            using (GraphicsPath clip = new GraphicsPath())
            {
                clip.AddEllipse(eye);
                g.SetClip(clip);
                float h = r * 2 * lid;
                using (LinearGradientBrush lb = new LinearGradientBrush(new RectangleF(eye.X, eye.Y - 1, eye.Width, h + 2), Color.FromArgb(232, 190, 150), Color.FromArgb(205, 160, 120), 90f))
                    g.FillRectangle(lb, eye.X, eye.Y, eye.Width, h);
                using (Pen lash = new Pen(Color.FromArgb(60, 40, 30), Math.Max(1.5f, r * 0.06f))) g.DrawLine(lash, eye.X, eye.Y + h, eye.Right, eye.Y + h);
                g.ResetClip();
            }
            using (Pen ring = new Pen(Color.FromArgb(40, 40, 48), Math.Max(1.5f, r * 0.06f))) g.DrawEllipse(ring, eye);
        }
    }

    public static void Snapshot(string path, bool single)
    {
        int s = UI.P(single ? 300 : 360);
        using (Bitmap b = new Bitmap(single ? s : s, single ? s : s / 2, PixelFormat.Format32bppArgb))
        {
            using (Graphics g = Graphics.FromImage(b))
            {
                UI.Hq(g);
                if (single)
                {
                    DrawEye(g, s * 0.29f, s * 0.5f, s * 0.24f, new PointF(s * 0.05f, s * 0.06f), 0);
                    DrawEye(g, s * 0.71f, s * 0.5f, s * 0.24f, new PointF(-s * 0.02f, s * 0.08f), 0);
                }
                else
                {
                    DrawEye(g, s * 0.26f, s * 0.25f, s * 0.22f, new PointF(s * 0.07f, s * 0.05f), 0);
                    DrawEye(g, s * 0.74f, s * 0.25f, s * 0.22f, new PointF(s * 0.07f, -s * 0.02f), 0);
                }
            }
            b.Save(path, ImageFormat.Png);
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        timer.Stop();
        Program.All.Remove(this);
        if (Program.All.Count == 0) Program.Quit();
        base.OnFormClosed(e);
    }
}
