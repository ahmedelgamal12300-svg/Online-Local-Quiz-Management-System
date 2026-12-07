using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace QuizApp
{
    public static class UI
    {
        public static readonly Color Blue = Color.FromArgb(37, 99, 160);
        public static readonly Color Navy = Color.FromArgb(24, 42, 68);
        public static readonly Color Page = Color.FromArgb(241, 245, 251);
        public static readonly Color Muted = Color.FromArgb(102, 115, 133);
        public static readonly Color Teal = Color.FromArgb(34, 178, 166);
        public static readonly Color Gold = Color.FromArgb(246, 184, 74);
        public static readonly Color White = Color.White;

        public static Label MakeLabel(string text, int x, int y)
        {
            return new Label { Text = text, Left = x, Top = y, AutoSize = true, ForeColor = Navy };
        }

        public static TextBox MakeText(int x, int y, int width)
        {
            return new TextBox { Left = x, Top = y, Width = width, Height = 32, BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.White, ForeColor = Navy, Font = new Font("Segoe UI", 10) };
        }

        public static HeroBanner MakeHeroBanner(string title, string subtitle, int height)
        {
            return new HeroBanner { Title = title, Subtitle = subtitle, Height = height, Dock = DockStyle.None };
        }

        public static Panel MakeMetricCard(string title, Color accent, out Label valueLabel)
        {
            var card = new Panel
            {
                Width = 205,
                Height = 105,
                BackColor = Color.White,
                Margin = new Padding(0, 0, 14, 0),
                Padding = new Padding(16, 12, 12, 10)
            };
            var stripe = new Panel { Dock = DockStyle.Left, Width = 5, BackColor = accent };
            var heading = MakeLabel(title.ToUpperInvariant(), 18, 12);
            heading.ForeColor = Muted;
            heading.Font = new Font("Segoe UI", 8, FontStyle.Bold);
            valueLabel = MakeLabel("0", 18, 38);
            valueLabel.Font = new Font("Segoe UI", 23, FontStyle.Bold);
            valueLabel.ForeColor = Navy;
            card.Controls.AddRange(new Control[] { stripe, heading, valueLabel });
            return card;
        }

        public static Button MakeButton(string text, int x, int y, int width, EventHandler onClick)
        {
            var b = new Button { Text = text, Left = x, Top = y, Width = width, Height = 36,
                FlatStyle = FlatStyle.Flat, BackColor = Blue, ForeColor = Color.White, Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 9, FontStyle.Bold), UseVisualStyleBackColor = false };
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(27, 119, 158);
            b.FlatAppearance.MouseDownBackColor = Navy;
            b.Click += onClick;
            return b;
        }

        public static ListView MakeList(params string[] columns)
        {
            var list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = false,
                HideSelection = false, MultiSelect = false, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White, ForeColor = Navy,
                Font = new Font("Segoe UI", 9.5f), HeaderStyle = ColumnHeaderStyle.Nonclickable };
            foreach (string c in columns) list.Columns.Add(c, 130);
            return list;
        }

        public static T Selected<T>(ListView list) where T : class
        {
            return list.SelectedItems.Count == 0 ? null : list.SelectedItems[0].Tag as T;
        }

        public static void AddRow(ListView list, object tag, params string[] cells)
        {
            var item = new ListViewItem(cells) { Tag = tag };
            if (list.Items.Count % 2 == 1) item.BackColor = Color.FromArgb(247, 250, 254);
            list.Items.Add(item);
        }

        public static void ApplyStudyBackground(Form form)
        {
            form.BackColor = Page;
        }

        public static void PaintPageBackground(Graphics graphics, Rectangle bounds)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0) return;
            using (var brush = new LinearGradientBrush(bounds, Color.FromArgb(248, 251, 255), Page, 90f))
                graphics.FillRectangle(brush, bounds);
            using (var brush = new SolidBrush(Color.FromArgb(18, Teal)))
                graphics.FillEllipse(brush, bounds.Right - 190, bounds.Bottom - 150, 230, 230);
            using (var brush = new SolidBrush(Color.FromArgb(13, Blue)))
                graphics.FillEllipse(brush, bounds.Left - 100, bounds.Top + 35, 180, 180);
        }

        public static void Info(string text) { MessageBox.Show(text, "Quiz App", MessageBoxButtons.OK, MessageBoxIcon.Information); }
        public static void Warn(string text) { MessageBox.Show(text, "Quiz App", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        public static bool Ask(string text) { return MessageBox.Show(text, "Quiz App", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes; }
    }

    public sealed class StudyTabPage : TabPage
    {
        public StudyTabPage(string title)
        {
            Text = title;
            BackColor = UI.Page;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            UI.PaintPageBackground(e.Graphics, ClientRectangle);
        }
    }

    public sealed class ReportsChart : Control
    {
        sealed class QuizSummary
        {
            public string Title;
            public double Average;
            public double PassRate;
            public int Attempts;
        }

        QuizSummary[] summaries = new QuizSummary[0];
        int passed, failed;

        public ReportsChart()
        {
            DoubleBuffered = true;
            BackColor = Color.White;
            ForeColor = UI.Navy;
            Font = new Font("Segoe UI", 8.5f);
        }

        public void SetData(IEnumerable<Quiz> quizzes, IEnumerable<Result> results)
        {
            var allResults = results.ToList();
            summaries = quizzes.Select(quiz =>
            {
                var attempts = allResults.Where(result => result.QuizId == quiz.Id).ToList();
                return new QuizSummary
                {
                    Title = quiz.Title,
                    Attempts = attempts.Count,
                    Average = attempts.Count == 0 ? 0 : attempts.Average(result => result.Percent),
                    PassRate = attempts.Count == 0 ? 0 : attempts.Count(result => result.Passed) * 100.0 / attempts.Count
                };
            }).Where(summary => summary.Attempts > 0)
              .OrderByDescending(summary => summary.Attempts)
              .ThenBy(summary => summary.Title)
              .Take(5)
              .ToArray();
            passed = allResults.Count(result => result.Passed);
            failed = allResults.Count - passed;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle bounds = ClientRectangle;
            using (var background = new SolidBrush(Color.White)) e.Graphics.FillRectangle(background, bounds);
            if (bounds.Width < 100 || bounds.Height < 100) return;

            int split = bounds.Width * 2 / 3;
            using (var titleFont = new Font(Font, FontStyle.Bold))
            using (var labelBrush = new SolidBrush(UI.Navy))
            using (var mutedBrush = new SolidBrush(UI.Muted))
            using (var gridPen = new Pen(Color.FromArgb(229, 235, 242), 1))
            using (var dividerPen = new Pen(Color.FromArgb(232, 237, 243), 1))
            using (var labelFont = new Font(Font.FontFamily, 7.5f))
            {
                e.Graphics.DrawString("QUIZ PERFORMANCE", titleFont, labelBrush, 16, 12);
                e.Graphics.DrawString("PASS / FAIL", titleFont, labelBrush, split + 18, 12);
                e.Graphics.DrawLine(dividerPen, split, 10, split, bounds.Height - 10);

                int left = 45, right = split - 16, top = 52, bottom = bounds.Height - 38;
                int chartWidth = Math.Max(1, right - left);
                int chartHeight = Math.Max(1, bottom - top);
                for (int tick = 0; tick <= 100; tick += 50)
                {
                    int y = top + chartHeight - chartHeight * tick / 100;
                    e.Graphics.DrawLine(gridPen, left, y, right, y);
                    e.Graphics.DrawString(tick + "%", labelFont, mutedBrush, 5, y - 7);
                }

                if (summaries.Length == 0)
                {
                    e.Graphics.DrawString("No quiz attempts yet.", Font, mutedBrush, left + 8, top + chartHeight / 2 - 8);
                }
                else
                {
                    float slot = chartWidth / (float)summaries.Length;
                    int barWidth = Math.Max(8, Math.Min(24, (int)(slot * 0.27f)));
                    using (var averageBrush = new SolidBrush(UI.Teal))
                    using (var passBrush = new SolidBrush(UI.Blue))
                    using (var legendFont = new Font(Font.FontFamily, 7.5f))
                    {
                        e.Graphics.FillRectangle(averageBrush, left, 33, 9, 8);
                        e.Graphics.DrawString("Average", legendFont, mutedBrush, left + 13, 30);
                        e.Graphics.FillRectangle(passBrush, left + 80, 33, 9, 8);
                        e.Graphics.DrawString("Pass rate", legendFont, mutedBrush, left + 93, 30);
                        for (int i = 0; i < summaries.Length; i++)
                        {
                            int x = left + (int)(slot * i + (slot - barWidth * 2 - 4) / 2);
                            int averageHeight = chartHeight * (int)Math.Round(summaries[i].Average) / 100;
                            int passHeight = chartHeight * (int)Math.Round(summaries[i].PassRate) / 100;
                            e.Graphics.FillRectangle(averageBrush, x, bottom - averageHeight, barWidth, Math.Max(2, averageHeight));
                            e.Graphics.FillRectangle(passBrush, x + barWidth + 4, bottom - passHeight, barWidth, Math.Max(2, passHeight));
                            string title = summaries[i].Title ?? "Quiz";
                            if (title.Length > 10) title = title.Substring(0, 9) + "…";
                            SizeF titleSize = e.Graphics.MeasureString(title, labelFont);
                            e.Graphics.DrawString(title, labelFont, mutedBrush, left + slot * i + (slot - titleSize.Width) / 2, bottom + 7);
                        }
                    }
                }

                int total = passed + failed;
                int diameter = Math.Min(112, Math.Max(68, bounds.Height - 100));
                Rectangle donut = new Rectangle(split + Math.Max(25, (bounds.Width - split - diameter) / 2), 42, diameter, diameter);
                if (total == 0)
                {
                    using (var emptyPen = new Pen(Color.FromArgb(226, 233, 241), 18))
                        e.Graphics.DrawEllipse(emptyPen, donut);
                    e.Graphics.DrawString("No attempts", labelFont, mutedBrush, split + 22, donut.Bottom + 9);
                }
                else
                {
                    float passSweep = passed * 360f / total;
                    using (var failPen = new Pen(Color.FromArgb(220, 91, 91), 18))
                    using (var passPen = new Pen(UI.Teal, 18))
                    {
                        e.Graphics.DrawArc(failPen, donut, -90 + passSweep, 360 - passSweep);
                        if (passed > 0) e.Graphics.DrawArc(passPen, donut, -90, passSweep);
                    }
                    string rate = (passed * 100 / total) + "%";
                    SizeF rateSize = e.Graphics.MeasureString(rate, titleFont);
                    e.Graphics.DrawString(rate, titleFont, labelBrush, donut.X + (donut.Width - rateSize.Width) / 2, donut.Y + donut.Height / 2 - rateSize.Height / 2);
                }
                int legendY = bounds.Height - 43;
                using (var passBrush = new SolidBrush(UI.Teal))
                using (var failBrush = new SolidBrush(Color.FromArgb(220, 91, 91)))
                {
                    e.Graphics.FillEllipse(passBrush, split + 18, legendY + 2, 9, 9);
                    e.Graphics.DrawString("Passed " + passed, labelFont, mutedBrush, split + 32, legendY);
                    e.Graphics.FillEllipse(failBrush, split + 100, legendY + 2, 9, 9);
                    e.Graphics.DrawString("Failed " + failed, labelFont, mutedBrush, split + 114, legendY);
                }
            }
        }
    }

    public sealed class ResultsChart : Control
    {
        Result[] results = new Result[0];

        public ResultsChart()
        {
            DoubleBuffered = true;
            BackColor = Color.White;
            ForeColor = UI.Navy;
            Font = new Font("Segoe UI", 8.5f);
        }

        public void SetResults(IEnumerable<Result> values)
        {
            results = values.OrderByDescending(r => r.Date).Take(6).OrderBy(r => r.Date).ToArray();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle bounds = ClientRectangle;
            using (var background = new SolidBrush(Color.White)) e.Graphics.FillRectangle(background, bounds);
            using (var titleFont = new Font(Font, FontStyle.Bold))
            using (var titleBrush = new SolidBrush(UI.Navy))
                e.Graphics.DrawString("RECENT SCORE TREND", titleFont, titleBrush, 16, 14);

            int left = 42, right = 14, top = 52, bottom = 38;
            int chartWidth = Math.Max(1, bounds.Width - left - right);
            int chartHeight = Math.Max(1, bounds.Height - top - bottom);
            using (var gridPen = new Pen(Color.FromArgb(226, 233, 241), 1))
            using (var labelBrush = new SolidBrush(UI.Muted))
            using (var labelFont = new Font(Font.FontFamily, 7.5f))
            {
                for (int tick = 0; tick <= 100; tick += 50)
                {
                    int y = top + chartHeight - chartHeight * tick / 100;
                    e.Graphics.DrawLine(gridPen, left, y, left + chartWidth, y);
                    e.Graphics.DrawString(tick + "%", labelFont, labelBrush, 5, y - 7);
                }

                if (results.Length == 0)
                {
                    using (var emptyFont = new Font(Font.FontFamily, 9))
                        e.Graphics.DrawString("Complete a quiz to see your progress.", emptyFont, labelBrush, left + 5, top + chartHeight / 2 - 8);
                    return;
                }

                float slot = chartWidth / (float)results.Length;
                int barWidth = Math.Max(12, Math.Min(34, (int)(slot * 0.55f)));
                using (var barBrush = new SolidBrush(UI.Teal))
                using (var valueFont = new Font(Font.FontFamily, 7, FontStyle.Bold))
                using (var valueBrush = new SolidBrush(UI.Navy))
                {
                    for (int i = 0; i < results.Length; i++)
                    {
                        int percent = Math.Max(0, Math.Min(100, results[i].Percent));
                        int barHeight = chartHeight * percent / 100;
                        int x = left + (int)(slot * i + (slot - barWidth) / 2);
                        int y = top + chartHeight - barHeight;
                        e.Graphics.FillRectangle(barBrush, x, y, barWidth, Math.Max(2, barHeight));
                        string value = percent + "%";
                        SizeF valueSize = e.Graphics.MeasureString(value, valueFont);
                        e.Graphics.DrawString(value, valueFont, valueBrush, x + (barWidth - valueSize.Width) / 2, Math.Max(top, y - 16));
                        string date = results[i].Date.ToString("dd/MM");
                        SizeF dateSize = e.Graphics.MeasureString(date, labelFont);
                        e.Graphics.DrawString(date, labelFont, labelBrush, x + (barWidth - dateSize.Width) / 2, top + chartHeight + 9);
                    }
                }
            }
        }
    }

    public sealed class HeroBanner : Panel
    {
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public bool ShowIllustration { get; set; } = true;

        public HeroBanner()
        {
            DoubleBuffered = true;
            ForeColor = Color.White;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Rectangle bounds = ClientRectangle;
            using (var brush = new LinearGradientBrush(bounds, Color.FromArgb(24, 56, 95), Color.FromArgb(40, 122, 166), 0f))
                e.Graphics.FillRectangle(brush, bounds);

            using (var brush = new SolidBrush(Color.FromArgb(30, Color.White)))
                e.Graphics.FillEllipse(brush, Width - 220, -70, 260, 210);
            using (var brush = new SolidBrush(Color.FromArgb(24, UI.Teal)))
                e.Graphics.FillEllipse(brush, Width - 155, Height - 72, 120, 120);

            DrawBrandMark(e.Graphics, 24, Math.Max(14, (Height - 42) / 2), 42);
            if (ShowIllustration) DrawBook(e.Graphics, Width - 180, Math.Max(12, (Height - 80) / 2));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var titleFont = new Font("Segoe UI", 19, FontStyle.Bold))
            using (var subtitleFont = new Font("Segoe UI", 9.5f))
            using (var brush = new SolidBrush(Color.White))
            {
                e.Graphics.DrawString(Title ?? "Quiz Management System", titleFont, brush, 82, 18);
                e.Graphics.DrawString(Subtitle ?? "Learn, practice and grow", subtitleFont, brush, 85, 55);
            }
        }

        static void DrawBrandMark(Graphics graphics, int x, int y, int size)
        {
            using (var badge = new SolidBrush(UI.Teal))
            using (var page = new SolidBrush(Color.White))
            using (var accent = new Pen(UI.Gold, Math.Max(2, size / 13f)))
            using (var outline = new Pen(Color.FromArgb(220, 244, 250), 1.5f))
            {
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                graphics.FillEllipse(badge, x, y, size, size);
                graphics.DrawEllipse(outline, x + 1, y + 1, size - 2, size - 2);
                Point[] leftPage = { new Point(x + 9, y + 13), new Point(x + size / 2 - 1, y + 11), new Point(x + size / 2 - 1, y + size - 11), new Point(x + 9, y + size - 14) };
                Point[] rightPage = { new Point(x + size / 2 + 1, y + 11), new Point(x + size - 9, y + 13), new Point(x + size - 9, y + size - 14), new Point(x + size / 2 + 1, y + size - 11) };
                graphics.FillPolygon(page, leftPage);
                graphics.FillPolygon(page, rightPage);
                graphics.DrawLine(accent, x + size / 2, y + 12, x + size / 2, y + size - 10);
            }
        }

        static void DrawBook(Graphics graphics, int x, int y)
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Point[] leftPage = { new Point(x, y + 12), new Point(x + 42, y + 4), new Point(x + 42, y + 61), new Point(x, y + 70) };
            Point[] rightPage = { new Point(x + 43, y + 4), new Point(x + 85, y + 13), new Point(x + 85, y + 70), new Point(x + 43, y + 61) };
            using (var pageBrush = new SolidBrush(Color.FromArgb(239, 248, 255)))
            using (var accentBrush = new SolidBrush(UI.Gold))
            using (var pen = new Pen(Color.FromArgb(208, 231, 244), 2))
            {
                graphics.FillPolygon(pageBrush, leftPage);
                graphics.FillPolygon(pageBrush, rightPage);
                graphics.DrawPolygon(pen, leftPage);
                graphics.DrawPolygon(pen, rightPage);
                graphics.FillEllipse(accentBrush, x + 65, y - 2, 20, 20);
            }
            using (var pen = new Pen(Color.FromArgb(93, 156, 190), 2))
            {
                graphics.DrawLine(pen, x + 10, y + 28, x + 33, y + 24);
                graphics.DrawLine(pen, x + 10, y + 39, x + 33, y + 35);
                graphics.DrawLine(pen, x + 52, y + 24, x + 75, y + 29);
                graphics.DrawLine(pen, x + 52, y + 35, x + 75, y + 40);
            }
        }
    }
}
