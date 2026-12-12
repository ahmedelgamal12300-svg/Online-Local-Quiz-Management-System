using System;
using System.ComponentModel;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace QuizApp
{
    public class MainForm : Form
    {
        public bool LoggedOut = false;
        bool isTeacher = Db.Me != null && Db.Me.Role == "Teacher";
        TabControl tabs = new TabControl();

        Label[] dashboardMetricValues = new Label[4];
        ListBox recentBox;
        ResultsChart resultsChart;
        ListView quizList;
        TextBox quizSearch, titleBox, descBox, minutesBox;
        ComboBox subjectBox;
        CheckedListBox subjectList;
        Label subjectStatus;
        CheckBox availableBox;
        ComboBox quizPicker, typeBox, correctBox;
        ListView questionList;
        TextBox questionBox, shortAnswerBox;
        TextBox[] optionBoxes = new TextBox[4];
        CheckBox[] rightChecks = new CheckBox[4];
        Label[] optionLabels = new Label[4];
        Label correctLabel, shortLabel;
        NumericUpDown marksBox;
        ListView resultList, userList, reportList, studentList;
        ReportsChart reportsChart;
        DataGridView databaseGrid;
        BindingSource databaseBinding;
        Label databaseStats;
        TextBox databaseSearch, userSearch, nameBox, usernameBox, emailBox, passwordBox;
        ComboBox databaseSubject;
        ComboBox roleBox;
        TextBox oldPass, newPass, confirmPass;
        ComboBox modeBox;
        Button exportButton, cancelExportButton;
        ProgressBar exportProgressBar;
        Label exportStatusLabel;
        CancellationTokenSource exportCancellation;
        bool closeAfterExport;

        sealed class ExportProgress
        {
            public int Completed { get; set; }
            public int Total { get; set; }
        }

        public MainForm()
        {
            if (LicenseManager.UsageMode == LicenseUsageMode.Designtime)
            {
                BuildDesignerPreview();
                return;
            }

            Text = "Quiz Management System";
            ClientSize = new Size(1100, 680);
            MinimumSize = new Size(950, 600);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = UI.Page;
            Font = new Font("Segoe UI", 10);
            UI.ApplyStudyBackground(this);

            var header = new HeroBanner { Dock = DockStyle.Top, Height = 72, Title = "Quiz Management System", Subtitle = "A smarter place to learn and assess", ShowIllustration = false };
            var appName = UI.MakeLabel("", 15, 14);
            appName.Font = new Font("Segoe UI", 14, FontStyle.Bold);
            appName.ForeColor = Color.White;
            var userName = UI.MakeLabel(Db.Me.Name + "  (" + Db.Me.Role + ")", 0, 18);
            userName.ForeColor = Color.White;
            userName.BackColor = Color.FromArgb(30, 255, 255, 255);
            userName.Font = new Font("Segoe UI", 9, FontStyle.Bold);
            userName.TextAlign = ContentAlignment.MiddleCenter;
            userName.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            userName.Left = 1100 - 250;
            userName.Top = 22;
            header.Controls.Add(appName);
            header.Controls.Add(userName);

            tabs.Dock = DockStyle.Fill;
            tabs.Alignment = TabAlignment.Left;
            tabs.SizeMode = TabSizeMode.Fixed;
            tabs.ItemSize = new Size(42, 170);
            tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
            tabs.DrawItem += DrawTab;
            tabs.Padding = new Point(14, 8);
            tabs.BackColor = UI.Page;

            Controls.Add(tabs);
            Controls.Add(header);

            BuildDashboard();
            BuildQuizzes();
            if (isTeacher) BuildQuestions();
            else BuildSubjects();
            BuildResults();
            if (isTeacher) { BuildUsers(); BuildReports(); BuildDatabase(); }
            BuildSettings();
            BuildNetwork();
            FormClosing += MainFormClosing;
            if (!isTeacher && (Db.Me.Subjects == null || Db.Me.Subjects.Count == 0)) tabs.SelectedIndex = 2;

            tabs.SelectedIndexChanged += (s, e) => RefreshAll();
            RefreshAll();
        }

        void BuildDesignerPreview()
        {
            Text = "Quiz Management System";
            ClientSize = new Size(1100, 680);
            MinimumSize = new Size(950, 600);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 10);

            var header = new Panel { Dock = DockStyle.Top, Height = 55, BackColor = UI.Blue };
            var title = UI.MakeLabel("Quiz Management System", 15, 14);
            title.Font = new Font("Segoe UI", 14, FontStyle.Bold);
            title.ForeColor = Color.White;
            header.Controls.Add(title);

            tabs.Dock = DockStyle.Fill;
            tabs.Alignment = TabAlignment.Left;
            tabs.SizeMode = TabSizeMode.Fixed;
            tabs.ItemSize = new Size(42, 170);
            tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
            tabs.DrawItem += DrawTab;

            foreach (string name in new[] { "Dashboard", "Quizzes", "Questions", "Results", "Users", "Reports", "Database", "Settings", "Network" })
            {
                var page = AddTab(name);
                page.Controls.Add(UI.MakeLabel(name + " preview", 25, 25));
            }

            Controls.Add(tabs);
            Controls.Add(header);
        }

        void DrawTab(object sender, DrawItemEventArgs e)
        {
            bool selected = (e.Index == tabs.SelectedIndex);
            Rectangle r = tabs.GetTabRect(e.Index);
            using (var brush = new SolidBrush(selected ? Color.FromArgb(37, 99, 160) : UI.Page))
                e.Graphics.FillRectangle(brush, r);
            if (selected)
            {
                using (var accent = new SolidBrush(UI.Teal))
                    e.Graphics.FillRectangle(accent, r.X, r.Y + 7, 4, r.Height - 14);
            }
            using (var tabFont = new Font("Segoe UI", 9, selected ? FontStyle.Bold : FontStyle.Regular))
                TextRenderer.DrawText(e.Graphics, tabs.TabPages[e.Index].Text, tabFont,
                    new Rectangle(r.X + 15, r.Y, r.Width - 15, r.Height), selected ? Color.White : UI.Navy,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        }

        TabPage AddTab(string title)
        {
            var page = new StudyTabPage(title);
            tabs.TabPages.Add(page);
            return page;
        }

        void RefreshAll()
        {
            FillDashboard();
            FillQuizzes();
            if (isTeacher) { FillQuizPicker(); FillQuestions(); FillUsers(); FillReports(); FillDatabase(); }
            else FillSubjects();
            FillResults();
        }

        void BuildDashboard()
        {
            var page = AddTab("Dashboard");
            var hero = UI.MakeHeroBanner("Welcome", "Your learning journey at a glance", 120);
            hero.Dock = DockStyle.Top;
            hero.Margin = new Padding(18);

            var metrics = new FlowLayoutPanel
            {
                Left = 24,
                Top = 145,
                Width = 900,
                Height = 118,
                BackColor = Color.Transparent,
                WrapContents = false,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
            };
            metrics.Controls.Add(UI.MakeMetricCard("Total quizzes", UI.Blue, out dashboardMetricValues[0]));
            metrics.Controls.Add(UI.MakeMetricCard("Available", UI.Teal, out dashboardMetricValues[1]));
            metrics.Controls.Add(UI.MakeMetricCard("Completed", UI.Gold, out dashboardMetricValues[2]));
            metrics.Controls.Add(UI.MakeMetricCard("Questions", Color.FromArgb(132, 102, 205), out dashboardMetricValues[3]));

            recentBox = new ListBox
            {
                Left = 24,
                Top = 310,
                Width = 540,
                Height = 235,
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.White,
                ForeColor = UI.Navy,
                Font = new Font("Segoe UI", 10),
                IntegralHeight = false
            };
            var recentHeading = UI.MakeLabel("RECENT RESULTS", 25, 282);
            recentHeading.Font = new Font("Segoe UI", 9, FontStyle.Bold);
            recentHeading.ForeColor = UI.Muted;
            resultsChart = new ResultsChart { Left = 580, Top = 282, Width = 305, Height = 263, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            page.Controls.AddRange(new Control[] { hero, metrics, recentHeading, recentBox, resultsChart });
        }

        void FillDashboard()
        {
            var relevantQuizzes = isTeacher ? Db.All.Quizzes : Db.All.Quizzes.Where(q => q.Available && Db.Me.Subjects != null
                && Db.Me.Subjects.Any(subject => string.Equals(subject, q.Subject, StringComparison.OrdinalIgnoreCase))).ToList();
            int available = isTeacher ? Db.All.Quizzes.Count(q => q.Available) : relevantQuizzes.Count;
            int questionCount = relevantQuizzes.Sum(q => Db.QuestionsOf(q.Id).Count);
            var mine = Db.MyResults();
            dashboardMetricValues[0].Text = relevantQuizzes.Count.ToString();
            dashboardMetricValues[1].Text = available.ToString();
            dashboardMetricValues[2].Text = mine.Count.ToString();
            dashboardMetricValues[3].Text = questionCount.ToString();
            resultsChart.SetResults(mine);
            recentBox.Items.Clear();
            foreach (Result r in mine.Take(8))
                recentBox.Items.Add(r.Date.ToString("dd/MM HH:mm") + "   " + r.Student + " - " + r.QuizTitle + " - " + r.Percent + "%");
        }

        void BuildQuizzes()
        {
            var page = AddTab("Quizzes");
            quizList = UI.MakeList("Title", "Subject", "Description", "Duration", "Questions", "Max score", "Available");
            quizList.Columns[2].Width = 220;

            var top = new Panel { Dock = DockStyle.Top, Height = 45 };
            quizSearch = UI.MakeText(75, 8, 200);
            quizSearch.TextChanged += (s, e) => FillQuizzes();
            top.Controls.AddRange(new Control[] { UI.MakeLabel("Search:", 10, 11), quizSearch,
                UI.MakeButton("Take selected quiz", 300, 6, 160, (s, e) => TakeQuiz()) });

            page.Controls.Add(quizList);
            page.Controls.Add(top);

            if (!isTeacher) return;
            var edit = new Panel { Dock = DockStyle.Bottom, Height = 155 };
            titleBox = UI.MakeText(80, 10, 200);
            subjectBox = new ComboBox { Left = 380, Top = 10, Width = 220, DropDownStyle = ComboBoxStyle.DropDown };
            subjectBox.Items.AddRange(Db.AvailableSubjects().Cast<object>().ToArray());
            descBox = UI.MakeText(80, 45, 330);
            minutesBox = UI.MakeText(500, 45, 60);
            availableBox = new CheckBox { Text = "Available to students", Left = 620, Top = 12, AutoSize = true, Checked = true };
            edit.Controls.AddRange(new Control[] { UI.MakeLabel("Title", 10, 13), titleBox, UI.MakeLabel("Subject", 310, 13), subjectBox,
                UI.MakeLabel("Description", 10, 48), descBox, UI.MakeLabel("Minutes", 430, 48), minutesBox, availableBox,
                UI.MakeButton("Add", 10, 95, 90, (s, e) => SaveQuiz(true)), UI.MakeButton("Update", 110, 95, 90, (s, e) => SaveQuiz(false)),
                UI.MakeButton("Delete", 210, 95, 90, (s, e) => DeleteQuiz()) });
            page.Controls.Add(edit);

            quizList.SelectedIndexChanged += (s, e) =>
            {
                Quiz q = UI.Selected<Quiz>(quizList);
                if (q == null) return;
                titleBox.Text = q.Title; subjectBox.Text = q.Subject; descBox.Text = q.Description;
                minutesBox.Text = q.Minutes.ToString(); availableBox.Checked = q.Available;
            };
        }

        void FillQuizzes()
        {
            quizList.Items.Clear();
            foreach (Quiz q in Db.All.Quizzes)
            {
                if (!isTeacher && (!q.Available || Db.Me.Subjects == null || !Db.Me.Subjects.Contains(q.Subject))) continue;
                if (q.Title.ToLower().IndexOf(quizSearch.Text.ToLower()) < 0) continue;
                UI.AddRow(quizList, q, q.Title, q.Subject, q.Description, q.Minutes + " min", Db.QuestionsOf(q.Id).Count.ToString(),
                          Db.MaxScore(q.Id).ToString(), q.Available ? "Yes" : "No");
            }
        }

        void SaveQuiz(bool isNew)
        {
            Quiz q = isNew ? new Quiz() : UI.Selected<Quiz>(quizList);
            if (q == null) { UI.Warn("Select a quiz first."); return; }
            int minutes;
            if (titleBox.Text.Trim() == "") { UI.Warn("Please enter a title."); return; }
            if (subjectBox.Text.Trim() == "") { UI.Warn("Please enter a subject."); return; }
            if (!int.TryParse(minutesBox.Text, out minutes) || minutes < 1) { UI.Warn("Minutes must be a number like 10."); return; }

            q.Title = titleBox.Text.Trim(); q.Subject = subjectBox.Text.Trim(); q.Description = descBox.Text.Trim();
            q.Minutes = minutes; q.Available = availableBox.Checked;
            if (isNew) { q.Id = Db.NewId(); Db.All.Quizzes.Add(q); }
            if (!Db.Save()) { RefreshAll(); return; }
            FillQuizzes();
        }

        void DeleteQuiz()
        {
            Quiz q = UI.Selected<Quiz>(quizList);
            if (q == null) { UI.Warn("Select a quiz first."); return; }
            if (!UI.Ask("Delete this quiz and all its questions?")) return;
            Db.DeleteQuiz(q);
            RefreshAll();
        }

        void TakeQuiz()
        {
            Quiz q = UI.Selected<Quiz>(quizList);
            if (q == null) { UI.Warn("Select a quiz first."); return; }
            if (!q.Available) { UI.Warn("This quiz is not available."); return; }
            if (!isTeacher && (Db.Me.Subjects == null || !Db.Me.Subjects.Contains(q.Subject))) { UI.Warn("Select this subject in My Subjects before taking its quiz."); return; }
            if (Db.QuestionsOf(q.Id).Count == 0) { UI.Warn("This quiz has no questions yet."); return; }
            new QuizForm(q).ShowDialog(this);
            RefreshAll();
        }

        void BuildSubjects()
        {
            var page = AddTab("My Subjects");
            page.Controls.AddRange(new Control[] {
                UI.MakeLabel("Choose the subjects you are studying. Only quizzes from selected subjects will appear.", 25, 25),
                subjectList = new CheckedListBox { Left = 25, Top = 65, Width = 420, Height = 390, CheckOnClick = true },
                UI.MakeButton("Save my subjects", 25, 470, 180, (s, e) => SaveSubjects())
            });
            subjectStatus = UI.MakeLabel("", 220, 480);
            page.Controls.Add(subjectStatus);
            FillSubjects();
        }

        void FillSubjects()
        {
            if (subjectList == null) return;
            subjectList.Items.Clear();
            List<string> selected = Db.Me.Subjects ?? new List<string>();
            foreach (string subject in Db.AvailableSubjects())
                subjectList.Items.Add(subject, selected.Any(s => string.Equals(s, subject, StringComparison.OrdinalIgnoreCase)));
            if (subjectList.Items.Count == 0) subjectStatus.Text = "No subjects are available yet.";
            else subjectStatus.Text = "";
        }

        void SaveSubjects()
        {
            List<string> selected = subjectList.CheckedItems.Cast<string>().ToList();
            if (selected.Count == 0) { UI.Warn("Select at least one subject."); return; }
            Db.Me.Subjects = selected;
            if (!Db.Save()) { RefreshAll(); return; }
            FillQuizzes();
            subjectStatus.Text = "Subjects saved. Your quiz list is updated.";
        }

        void BuildQuestions()
        {
            var page = AddTab("Questions");
            questionList = UI.MakeList("Question", "Type", "Correct answer", "Marks");
            questionList.Columns[0].Width = 380;
            questionList.Columns[2].Width = 200;

            var top = new Panel { Dock = DockStyle.Top, Height = 45 };
            quizPicker = new ComboBox { Left = 75, Top = 8, Width = 280, DropDownStyle = ComboBoxStyle.DropDownList };
            quizPicker.SelectedIndexChanged += (s, e) => FillQuestions();
            top.Controls.AddRange(new Control[] { UI.MakeLabel("Quiz:", 10, 11), quizPicker });

            var edit = new Panel { Dock = DockStyle.Bottom, Height = 235 };
            questionBox = UI.MakeText(80, 10, 600);
            typeBox = new ComboBox { Left = 80, Top = 45, Width = 170, DropDownStyle = ComboBoxStyle.DropDownList };
            typeBox.Items.AddRange(Question.Types);
            typeBox.SelectedIndex = 0;
            typeBox.SelectedIndexChanged += (s, e) => UpdateEditor();
            marksBox = new NumericUpDown { Left = 330, Top = 45, Width = 60, Minimum = 1, Maximum = 50, Value = 1 };
            edit.Controls.AddRange(new Control[] { UI.MakeLabel("Question", 10, 13), questionBox, UI.MakeLabel("Type", 10, 48), typeBox,
                UI.MakeLabel("Marks", 270, 48), marksBox });

            for (int i = 0; i < 4; i++)
            {
                int x = 80 + (i % 2) * 360, y = 85 + (i / 2) * 35;
                optionLabels[i] = UI.MakeLabel("" + (char)('A' + i), x - 20, y + 3);
                optionBoxes[i] = UI.MakeText(x, y, 240);
                rightChecks[i] = new CheckBox { Text = "right", Left = x + 250, Top = y + 2, AutoSize = true };
                edit.Controls.AddRange(new Control[] { optionLabels[i], optionBoxes[i], rightChecks[i] });
            }
            correctLabel = UI.MakeLabel("Correct answer", 10, 160);
            correctBox = new ComboBox { Left = 120, Top = 157, Width = 90, DropDownStyle = ComboBoxStyle.DropDownList };
            shortLabel = UI.MakeLabel("Accepted answers (separate with | )", 10, 88);
            shortAnswerBox = UI.MakeText(250, 85, 300);
            edit.Controls.AddRange(new Control[] { correctLabel, correctBox, shortLabel, shortAnswerBox,
                UI.MakeButton("Add", 10, 195, 90, (s, e) => SaveQuestion(true)), UI.MakeButton("Update", 110, 195, 90, (s, e) => SaveQuestion(false)),
                UI.MakeButton("Delete", 210, 195, 90, (s, e) => DeleteQuestion()) });

            page.Controls.Add(questionList);
            page.Controls.Add(top);
            page.Controls.Add(edit);

            questionList.SelectedIndexChanged += (s, e) =>
            {
                Question q = UI.Selected<Question>(questionList);
                if (q == null) return;
                typeBox.SelectedItem = q.QuestionType;          // this also changes which controls are visible
                questionBox.Text = q.Text;
                marksBox.Value = q.Marks;
                for (int i = 0; i < 4; i++)
                {
                    optionBoxes[i].Text = i < q.Options.Count ? q.Options[i] : "";
                    rightChecks[i].Checked = q.QuestionType == "Multiple answers" && (q.Answer ?? "").ToUpper().Contains((char)('A' + i));
                }
                shortAnswerBox.Text = q.QuestionType == "Short answer" ? q.Answer : "";
                if (q.QuestionType == "Multiple choice" || q.QuestionType == "True / False") correctBox.SelectedIndex = q.Correct;
            };
            UpdateEditor();
        }

        void UpdateEditor()
        {
            string type = typeBox.SelectedItem.ToString();
            bool choices = (type == "Multiple choice" || type == "Multiple answers");
            for (int i = 0; i < 4; i++)
            {
                optionLabels[i].Visible = optionBoxes[i].Visible = choices;
                rightChecks[i].Visible = (type == "Multiple answers");
            }
            shortLabel.Visible = shortAnswerBox.Visible = (type == "Short answer");
            correctLabel.Visible = correctBox.Visible = (type == "Multiple choice" || type == "True / False");

            correctBox.Items.Clear();
            if (type == "True / False") correctBox.Items.AddRange(new object[] { "True", "False" });
            else correctBox.Items.AddRange(new object[] { "A", "B", "C", "D" });
            correctBox.SelectedIndex = 0;
        }

        void FillQuizPicker()
        {
            int index = quizPicker.SelectedIndex;          // remember which quiz was picked
            quizPicker.Items.Clear();
            foreach (Quiz q in Db.All.Quizzes) quizPicker.Items.Add(q.Title);
            if (quizPicker.Items.Count > 0) quizPicker.SelectedIndex = Math.Max(0, Math.Min(index, quizPicker.Items.Count - 1));
        }

        Quiz PickedQuiz()
        {
            return quizPicker.SelectedIndex < 0 ? null : Db.All.Quizzes[quizPicker.SelectedIndex];
        }

        void FillQuestions()
        {
            questionList.Items.Clear();
            Quiz quiz = PickedQuiz();
            if (quiz == null) return;
            foreach (Question q in Db.QuestionsOf(quiz.Id))
                UI.AddRow(questionList, q, q.Text, q.QuestionType, q.CorrectText(), q.Marks.ToString());
        }

        void SaveQuestion(bool isNew)
        {
            Quiz quiz = PickedQuiz();
            Question q = isNew ? new Question() : UI.Selected<Question>(questionList);
            if (quiz == null || q == null) { UI.Warn(isNew ? "Create a quiz first." : "Select a question first."); return; }
            if (questionBox.Text.Trim() == "") { UI.Warn("Please write the question."); return; }

            string type = typeBox.SelectedItem.ToString();
            var options = new System.Collections.Generic.List<string>();
            int correct = 0;
            string answer = null;

            if (type == "True / False")
            {
                options.AddRange(new[] { "True", "False" });
                correct = correctBox.SelectedIndex;
            }
            else if (type == "Short answer")
            {
                answer = shortAnswerBox.Text.Trim();
                if (answer == "") { UI.Warn("Please write the accepted answer."); return; }
            }
            else
            {
                if (optionBoxes.Any(b => b.Text.Trim() == "")) { UI.Warn("Please fill all 4 answers."); return; }
                options = optionBoxes.Select(b => b.Text.Trim()).ToList();
                if (type == "Multiple choice") correct = correctBox.SelectedIndex;
                else
                {
                    for (int i = 0; i < 4; i++) if (rightChecks[i].Checked) answer += (char)('A' + i);
                    if (answer == null) { UI.Warn("Tick at least one right answer."); return; }
                }
            }

            q.QuizId = quiz.Id; q.Text = questionBox.Text.Trim(); q.Type = type;
            q.Options = options; q.Correct = correct; q.Answer = answer; q.Marks = (int)marksBox.Value;
            if (isNew) { q.Id = Db.NewId(); Db.All.Questions.Add(q); }
            if (!Db.Save()) { RefreshAll(); return; }
            FillQuestions();
            FillQuizzes();
        }

        void DeleteQuestion()
        {
            Question q = UI.Selected<Question>(questionList);
            if (q == null) { UI.Warn("Select a question first."); return; }
            if (!UI.Ask("Delete this question?")) return;
            Db.All.Questions.Remove(q);
            if (!Db.Save()) { RefreshAll(); return; }
            FillQuestions();
        }

        void BuildResults()
        {
            var page = AddTab("Results");
            resultList = UI.MakeList("Student", "Quiz", "Score", "Percentage", "Status", "Correct", "Wrong", "Date");
            page.Controls.Add(resultList);
        }

        void FillResults()
        {
            resultList.Items.Clear();
            foreach (Result r in Db.MyResults())
                UI.AddRow(resultList, r, r.Student, r.QuizTitle, r.Score + " / " + r.Total, r.Percent + "%", r.Passed ? "Pass" : "Fail",
                          r.CorrectCount.ToString(), r.WrongCount.ToString(), r.Date.ToString("dd/MM/yyyy HH:mm"));
        }

        void BuildUsers()
        {
            var page = AddTab("Users");
            userList = UI.MakeList("Name", "Username", "Email", "Role");
            userList.Columns[2].Width = 220;

            var top = new Panel { Dock = DockStyle.Top, Height = 45 };
            userSearch = UI.MakeText(75, 8, 250);
            userSearch.TextChanged += (s, e) => FillUsers();
            top.Controls.AddRange(new Control[] { UI.MakeLabel("Search:", 10, 11), userSearch });

            var edit = new Panel { Dock = DockStyle.Bottom, Height = 130 };
            nameBox = UI.MakeText(90, 10, 200); usernameBox = UI.MakeText(90, 45, 200);
            emailBox = UI.MakeText(420, 10, 220); passwordBox = UI.MakeText(420, 45, 220);
            roleBox = new ComboBox { Left = 740, Top = 10, Width = 110, DropDownStyle = ComboBoxStyle.DropDownList };
            roleBox.Items.AddRange(new object[] { "Student", "Teacher" });
            roleBox.SelectedIndex = 0;
            edit.Controls.AddRange(new Control[] { UI.MakeLabel("Name", 10, 13), nameBox, UI.MakeLabel("Username", 10, 48), usernameBox,
                UI.MakeLabel("Email", 330, 13), emailBox, UI.MakeLabel("Password", 330, 48), passwordBox, UI.MakeLabel("Role", 690, 13), roleBox,
                UI.MakeLabel("(leave the password empty to keep the old one when updating)", 90, 80),
                UI.MakeButton("Add", 10, 95, 90, (s, e) => SaveUser(true)), UI.MakeButton("Update", 110, 95, 90, (s, e) => SaveUser(false)),
                UI.MakeButton("Delete", 210, 95, 90, (s, e) => DeleteUser()) });

            page.Controls.Add(userList);
            page.Controls.Add(top);
            page.Controls.Add(edit);

            userList.SelectedIndexChanged += (s, e) =>
            {
                User u = UI.Selected<User>(userList);
                if (u == null) return;
                nameBox.Text = u.Name; usernameBox.Text = u.Username; emailBox.Text = u.Email;
                passwordBox.Text = ""; roleBox.SelectedItem = u.Role;
            };
        }

        void FillUsers()
        {
            userList.Items.Clear();
            foreach (User u in Db.All.Users)
                if ((u.Name + u.Username + u.Email).ToLower().Contains(userSearch.Text.ToLower()))
                    UI.AddRow(userList, u, u.Name, u.Username, u.Email, u.Role);
        }

        void SaveUser(bool isNew)
        {
            User u = isNew ? new User() : UI.Selected<User>(userList);
            if (u == null) { UI.Warn("Select a user first."); return; }
            string error = Db.CheckUser(nameBox.Text, usernameBox.Text.Trim(), emailBox.Text.Trim(), passwordBox.Text, isNew, isNew ? null : u);
            if (error != null) { UI.Warn(error); return; }

            u.Name = nameBox.Text.Trim(); u.Username = usernameBox.Text.Trim(); u.Email = emailBox.Text.Trim();
            u.Role = roleBox.SelectedItem.ToString();
            if (passwordBox.Text != "") u.Password = Db.Hash(passwordBox.Text);
            if (isNew) Db.All.Users.Add(u);
            if (!Db.Save()) { RefreshAll(); return; }
            FillUsers();
        }

        void DeleteUser()
        {
            User u = UI.Selected<User>(userList);
            if (u == null) { UI.Warn("Select a user first."); return; }
            if (u == Db.Me) { UI.Warn("You cannot delete the account you are using."); return; }
            if (!UI.Ask("Delete " + u.Name + "?")) return;
            Db.All.Users.Remove(u);
            if (!Db.Save()) { RefreshAll(); return; }
            FillUsers();
        }

        void BuildDatabase()
        {
            var page = AddTab("Database");
            databaseSearch = UI.MakeText(75, 8, 220);
            databaseSearch.TextChanged += (s, e) => FillDatabase();
            databaseSubject = new ComboBox { Left = 390, Top = 8, Width = 220, DropDownStyle = ComboBoxStyle.DropDownList };
            databaseSubject.Items.Add("All subjects");
            databaseSubject.Items.AddRange(Db.AvailableSubjects().Cast<object>().ToArray());
            databaseSubject.SelectedIndex = 0;
            databaseSubject.SelectedIndexChanged += (s, e) => FillDatabase();
            databaseStats = UI.MakeLabel("", 640, 12);
            databaseBinding = new BindingSource();
            databaseGrid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AutoGenerateColumns = true,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                DataSource = databaseBinding,
                BackgroundColor = Color.White,
                RowHeadersVisible = false
            };
            databaseGrid.CellDoubleClick += (s, e) => EditDatabaseQuiz();

            var top = new Panel { Dock = DockStyle.Top, Height = 45 };
            top.Controls.AddRange(new Control[] { UI.MakeLabel("Search:", 10, 11), databaseSearch,
                UI.MakeLabel("Subject:", 325, 11), databaseSubject,
                UI.MakeButton("Reload", 625, 6, 90, (s, e) => FillDatabase()), databaseStats });
            page.Controls.Add(databaseGrid);
            page.Controls.Add(top);
        }

        void FillDatabase()
        {
            if (databaseGrid == null) return;
            try
            {
                string subject = databaseSubject.SelectedIndex <= 0 ? "" : databaseSubject.Text;
                databaseBinding.DataSource = Db.LoadQuizTable(databaseSearch.Text, subject);
                databaseStats.Text = "Quizzes: " + Db.DatabaseQuizCount() + "   Questions: " + Db.DatabaseQuestionCount();
            }
            catch (SqlException ex)
            {
                databaseBinding.DataSource = new DataTable();
                databaseStats.Text = "Database unavailable";
                UI.Warn("Could not load database records.\n\n" + ex.Message);
            }
        }

        void EditDatabaseQuiz()
        {
            if (databaseGrid.CurrentRow == null || databaseGrid.CurrentRow.Cells["ID"].Value == null) return;
            int id = Convert.ToInt32(databaseGrid.CurrentRow.Cells["ID"].Value);
            for (int index = 0; index < quizList.Items.Count; index++)
            {
                Quiz quiz = quizList.Items[index].Tag as Quiz;
                if (quiz != null && quiz.Id == id)
                {
                    tabs.SelectedTab = tabs.TabPages.Cast<TabPage>().First(page => page.Text == "Quizzes");
                    quizList.Items[index].Selected = true;
                    quizList.Items[index].Focused = true;
                    return;
                }
            }
        }

        void BuildReports()
        {
            var page = AddTab("Reports");
            reportList = UI.MakeList("Quiz", "Attempts", "Average %", "Pass rate %", "Highest %");
            studentList = UI.MakeList("Student", "Quizzes done", "Average %");
            reportList.Dock = DockStyle.Top; reportList.Height = 200;

            reportsChart = new ReportsChart { Dock = DockStyle.Top, Height = 235 };

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 75 };
            exportButton = UI.MakeButton("Export results to CSV", 5, 8, 200, async (s, e) => await ExportCsvAsync());
            cancelExportButton = UI.MakeButton("Cancel", 895, 8, 90, (s, e) => exportCancellation?.Cancel());
            cancelExportButton.Enabled = false;
            exportProgressBar = new ProgressBar { Left = 215, Top = 14, Width = 260, Height = 22, Minimum = 0, Maximum = 100 };
            exportStatusLabel = UI.MakeLabel("Ready", 490, 17);
            exportStatusLabel.MaximumSize = new Size(300, 0);
            cancelExportButton.Left = 800;
            bottom.Controls.AddRange(new Control[] { exportButton, exportProgressBar, exportStatusLabel, cancelExportButton });

            page.Controls.Add(studentList);
            page.Controls.Add(reportList);
            page.Controls.Add(bottom);
            page.Controls.Add(reportsChart);
        }

        void FillReports()
        {
            reportsChart.SetData(Db.All.Quizzes, Db.All.Results);
            reportList.Items.Clear();
            foreach (Quiz q in Db.All.Quizzes)
            {
                var rs = Db.All.Results.Where(r => r.QuizId == q.Id).ToList();
                if (rs.Count == 0) UI.AddRow(reportList, q, q.Title, "0", "-", "-", "-");
                else UI.AddRow(reportList, q, q.Title, rs.Count.ToString(), Math.Round(rs.Average(r => r.Percent), 1).ToString(),
                               (rs.Count(r => r.Passed) * 100 / rs.Count).ToString(), rs.Max(r => r.Percent).ToString());
            }
            studentList.Items.Clear();
            foreach (var g in Db.All.Results.GroupBy(r => r.Username))
                UI.AddRow(studentList, null, g.First().Student, g.Count().ToString(), Math.Round(g.Average(r => r.Percent), 1).ToString());
        }

        async Task ExportCsvAsync()
        {
            if (exportCancellation != null) return;
            var dialog = new SaveFileDialog { Filter = "CSV file|*.csv", FileName = "results.csv" };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            List<Result> results = Db.All.Results.Select(result => new Result
            {
                Student = result.Student, QuizTitle = result.QuizTitle, Score = result.Score, Total = result.Total,
                Date = result.Date
            }).ToList();
            var cancellation = new CancellationTokenSource();
            exportCancellation = cancellation;
            string temporaryPath = dialog.FileName + "." + Guid.NewGuid().ToString("N") + ".tmp";
            var progress = new Progress<ExportProgress>(UpdateExportProgress);
            exportButton.Enabled = false;
            cancelExportButton.Enabled = true;
            exportProgressBar.Value = 0;
            exportStatusLabel.Text = "Preparing export...";

            try
            {
                byte[] bytes = await Task.Run(() => Encoding.UTF8.GetBytes(BuildResultsCsv(results, progress, cancellation.Token)), cancellation.Token);
                cancellation.Token.ThrowIfCancellationRequested();
                using (var file = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 8192, FileOptions.Asynchronous))
                {
                    exportStatusLabel.Text = "Writing CSV file...";
                    await file.WriteAsync(bytes, 0, bytes.Length, cancellation.Token);
                    await file.FlushAsync(cancellation.Token);
                }
                cancellation.Token.ThrowIfCancellationRequested();
                File.Move(temporaryPath, dialog.FileName, true);
                exportProgressBar.Value = 100;
                exportStatusLabel.Text = "Completed - " + results.Count + " result(s) exported.";
                UI.Info("Results exported successfully to:\n" + dialog.FileName);
            }
            catch (OperationCanceledException)
            {
                exportStatusLabel.Text = "Cancelled - no output file was changed.";
            }
            catch (Exception ex)
            {
                exportStatusLabel.Text = "Export failed.";
                UI.Warn("The results report could not be exported.\n\n" + ex.Message);
            }
            finally
            {
                if (File.Exists(temporaryPath))
                {
                    try { File.Delete(temporaryPath); }
                    catch (Exception ex) { UI.Warn("The temporary export file could not be removed: " + ex.Message); }
                }
                exportCancellation = null;
                cancellation.Dispose();
                exportButton.Enabled = true;
                cancelExportButton.Enabled = false;
                if (closeAfterExport && !IsDisposed) BeginInvoke(new Action(Close));
            }
        }

        static string BuildResultsCsv(List<Result> results, IProgress<ExportProgress> progress, CancellationToken token)
        {
            var text = new StringBuilder("Student,Quiz,Score,Total,Percent,Status,Date\r\n");
            int total = results.Count;
            int lastReportedPercent = -1;
            for (int index = 0; index < total; index++)
            {
                token.ThrowIfCancellationRequested();
                Result result = results[index];
                text.Append(CsvField(result.Student)).Append(',').Append(CsvField(result.QuizTitle)).Append(',')
                    .Append(result.Score).Append(',').Append(result.Total).Append(',').Append(result.Percent).Append(',')
                    .Append(result.Passed ? "Pass" : "Fail").Append(',')
                    .AppendLine(result.Date.ToString("yyyy-MM-dd HH:mm"));
                int completed = index + 1;
                int percent = (int)((long)completed * 100 / total);
                if (percent != lastReportedPercent)
                {
                    progress.Report(new ExportProgress { Completed = completed, Total = total });
                    lastReportedPercent = percent;
                }
            }
            if (total == 0) progress.Report(new ExportProgress { Completed = 0, Total = 0 });
            return text.ToString();
        }

        static string CsvField(string value)
        {
            return "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
        }

        void UpdateExportProgress(ExportProgress progress)
        {
            if (IsDisposed || progress == null) return;
            exportProgressBar.Value = progress.Total == 0 ? 100 : Math.Min(100, progress.Completed * 100 / progress.Total);
            exportStatusLabel.Text = progress.Total == 0
                ? "No results to export."
                : "Processing " + progress.Completed + " of " + progress.Total + " results...";
        }

        void MainFormClosing(object sender, FormClosingEventArgs e)
        {
            if (exportCancellation == null) return;
            e.Cancel = true;
            closeAfterExport = true;
            exportCancellation.Cancel();
        }

        void BuildNetwork()
        {
            var page = AddTab("Network");
            var intro = UI.MakeHeroBanner("Quiz Network", "Share quiz updates between connected course clients", 125);
            intro.Dock = DockStyle.Top;
            var serverInfo = UI.MakeLabel("Server: start listening on a TCP port, view connected clients, and broadcast course updates.", 30, 165);
            serverInfo.MaximumSize = new Size(800, 45);
            var clientInfo = UI.MakeLabel("Client: connect using the server address and port, then send updates and receive replies continuously.", 30, 215);
            clientInfo.MaximumSize = new Size(800, 45);
            page.Controls.AddRange(new Control[] {
                intro, serverInfo, clientInfo,
                UI.MakeButton("Open server console", 30, 285, 210, (s, e) => new QuizServerForm().Show(this)),
                UI.MakeButton("Connect as client", 255, 285, 210, (s, e) => new QuizClientForm().Show(this)),
                UI.MakeLabel("For a local test, start the server on port 5055 and connect a client to 127.0.0.1:5055.", 30, 345)
            });
        }

        void BuildSettings()
        {
            var page = AddTab("Settings");
            oldPass = UI.MakeText(180, 150, 220); newPass = UI.MakeText(180, 185, 220); confirmPass = UI.MakeText(180, 220, 220);
            oldPass.UseSystemPasswordChar = newPass.UseSystemPasswordChar = confirmPass.UseSystemPasswordChar = true;
            modeBox = new ComboBox { Left = 180, Top = 345, Width = 220, DropDownStyle = ComboBoxStyle.DropDownList };
            modeBox.Items.AddRange(new object[] { "Local (this computer)", "Online (planned)" });
            modeBox.SelectedIndex = 0;
            modeBox.SelectionChangeCommitted += (s, e) =>
            {
                if (modeBox.SelectedIndex == 1) UI.Info("Online database storage is not implemented. TCP quiz sharing is available in the Network tab; this app continues using local data.");
                modeBox.SelectedIndex = 0;
            };

            var profile = UI.MakeLabel("Name: " + Db.Me.Name + "\nUsername: " + Db.Me.Username + "\nEmail: " + Db.Me.Email + "\nRole: " + Db.Me.Role, 25, 20);
            profile.Font = new Font("Segoe UI", 11);
            page.Controls.AddRange(new Control[] { profile, UI.MakeLabel("Change password", 25, 115), UI.MakeLabel("Old password", 25, 153), oldPass,
                UI.MakeLabel("New password", 25, 188), newPass, UI.MakeLabel("Confirm", 25, 223), confirmPass,
                UI.MakeButton("Change password", 180, 258, 220, (s, e) => ChangePassword()),
                UI.MakeLabel("Application", 25, 310), UI.MakeLabel("Data mode", 25, 348), modeBox,
                UI.MakeButton("Logout", 25, 420, 120, (s, e) => Logout()) });
        }

        void ChangePassword()
        {
            if (!Db.VerifyPassword(oldPass.Text, Db.Me.Password)) { UI.Warn("The old password is wrong."); return; }
            if (newPass.Text.Length < 6) { UI.Warn("The new password must be at least 6 characters."); return; }
            if (newPass.Text != confirmPass.Text) { UI.Warn("The new passwords are not the same."); return; }
            Db.Me.Password = Db.Hash(newPass.Text);
            if (!Db.Save()) { RefreshAll(); return; }
            oldPass.Clear(); newPass.Clear(); confirmPass.Clear();
            UI.Info("Password changed.");
        }

        void Logout()
        {
            if (!UI.Ask("Do you want to logout?")) return;
            LoggedOut = true;
            Close();
        }
    }
}
