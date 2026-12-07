using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace QuizApp
{
    public class LoginForm : Form
    {
        TextBox userBox, passBox;
        CheckBox rememberBox;
        Label errorLabel;
        string rememberFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "remember.txt");

        public LoginForm()
        {
            Text = "Quiz Management System - Login";
            ClientSize = new Size(500, 535);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = UI.Page;
            Font = new Font("Segoe UI", 10);
            UI.ApplyStudyBackground(this);

            var hero = UI.MakeHeroBanner("Welcome back", "Sign in to continue your learning journey", 125);
            hero.Dock = DockStyle.Top;
            userBox = UI.MakeText(45, 170, 410);
            passBox = UI.MakeText(45, 232, 410);
            passBox.UseSystemPasswordChar = true;
            rememberBox = new CheckBox { Text = "Remember me", Left = 45, Top = 274, AutoSize = true, ForeColor = UI.Muted };
            errorLabel = UI.MakeLabel("", 45, 307);
            errorLabel.ForeColor = Color.Firebrick;

            var forgotPasswordButton = UI.MakeButton("Forgot password?", 315, 268, 140, (s, e) => ShowPasswordRecoveryHelp());
            var loginButton = UI.MakeButton("Sign in", 45, 340, 410, (s, e) => DoLogin());
            var registerButton = UI.MakeButton("Create a new account", 45, 382, 410, (s, e) => new RegisterForm().ShowDialog());
            AcceptButton = loginButton;

            Controls.AddRange(new Control[] { hero, UI.MakeLabel("Username or email", 45, 145), userBox,
                UI.MakeLabel("Password", 45, 207), passBox, rememberBox, forgotPasswordButton, errorLabel, loginButton, registerButton,
                UI.MakeLabel("Teacher: teacher@quiz.com / Teacher@123", 45, 447),
                UI.MakeLabel("Student: student / Student@123", 45, 470) });

            if (File.Exists(rememberFile)) { userBox.Text = File.ReadAllText(rememberFile); rememberBox.Checked = true; }
        }

        void DoLogin()
        {
            if (userBox.Text.Trim() == "" || passBox.Text == "")
            {
                errorLabel.Text = "Please enter your username and password.";
                return;
            }
            User user = Db.Login(userBox.Text, passBox.Text);
            if (user == null)
            {
                errorLabel.Text = "Wrong username or password.";
                return;
            }

            if (rememberBox.Checked) File.WriteAllText(rememberFile, user.Username);
            else if (File.Exists(rememberFile)) File.Delete(rememberFile);

            Db.Me = user;
            DialogResult = DialogResult.OK;
        }

        void ShowPasswordRecoveryHelp()
        {
            using (var recovery = new PasswordRecoveryForm())
                recovery.ShowDialog(this);
        }
    }

    public class PasswordRecoveryForm : Form
    {
        readonly TextBox emailBox, codeBox, passwordBox, confirmBox;
        readonly Button sendCodeButton, resetButton;
        readonly Label statusLabel;
        string resetEmail, resetCodeHash;
        DateTime resetExpiresAt;
        int failedAttempts;

        public PasswordRecoveryForm()
        {
            Text = "Reset password";
            ClientSize = new Size(380, 465);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            Font = new Font("Segoe UI", 10);
            UI.ApplyStudyBackground(this);

            emailBox = UI.MakeText(30, 40, 320);
            sendCodeButton = UI.MakeButton("Send reset code", 30, 82, 190, async (s, e) => await SendResetCode());
            var settingsButton = UI.MakeButton("Email settings", 230, 82, 120, (s, e) => ShowEmailSettings());
            codeBox = UI.MakeText(30, 185, 320);
            passwordBox = UI.MakeText(30, 250, 320);
            passwordBox.UseSystemPasswordChar = true;
            confirmBox = UI.MakeText(30, 310, 320);
            confirmBox.UseSystemPasswordChar = true;
            statusLabel = UI.MakeLabel("A reset code will be sent to the email on your account.", 30, 118);
            statusLabel.MaximumSize = new Size(320, 35);
            resetButton = UI.MakeButton("Set new password", 30, 350, 320, (s, e) => ResetPassword());
            var cancelButton = UI.MakeButton("Cancel", 30, 390, 320, (s, e) => Close());

            codeBox.Enabled = passwordBox.Enabled = confirmBox.Enabled = resetButton.Enabled = false;
            Controls.AddRange(new Control[] {
                UI.MakeLabel("Account email", 30, 15), emailBox, sendCodeButton, settingsButton, statusLabel,
                UI.MakeLabel("Reset code", 30, 160), codeBox,
                UI.MakeLabel("New password (6+ characters)", 30, 225), passwordBox,
                UI.MakeLabel("Confirm new password", 30, 285), confirmBox,
                resetButton, cancelButton
            });
        }

        void ShowEmailSettings()
        {
            try
            {
                using (var settings = new EmailSettingsForm())
                    settings.ShowDialog(this);
            }
            catch (InvalidOperationException ex)
            {
                UI.Warn(ex.Message);
            }
        }

        async Task SendResetCode()
        {
            string email = emailBox.Text.Trim();
            if (email == "")
            {
                UI.Warn("Please enter the email address on your account.");
                return;
            }

            PasswordRecoveryEmail.Settings settings;
            try
            {
                settings = PasswordRecoveryEmail.GetSettings();
            }
            catch (InvalidOperationException ex)
            {
                UI.Warn(ex.Message);
                return;
            }
            catch (FormatException ex)
            {
                UI.Warn("The configured SMTP sender address is invalid: " + ex.Message);
                return;
            }

            User user = Db.All.Users.FirstOrDefault(u => !string.IsNullOrWhiteSpace(u.Email)
                && string.Equals(u.Email.Trim(), email, StringComparison.OrdinalIgnoreCase));
            resetCodeHash = null;
            resetEmail = email;
            resetExpiresAt = DateTime.MinValue;
            failedAttempts = 0;
            sendCodeButton.Enabled = false;

            try
            {
                if (user != null)
                {
                    string code = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
                    await PasswordRecoveryEmail.SendAsync(settings, user.Email.Trim(), code);
                    resetCodeHash = HashResetCode(code);
                    resetExpiresAt = DateTime.UtcNow.AddMinutes(10);
                }

                codeBox.Enabled = passwordBox.Enabled = confirmBox.Enabled = resetButton.Enabled = true;
                statusLabel.Text = "If this email belongs to an account, a reset code has been sent. It expires in 10 minutes.";
            }
            catch (SmtpException ex)
            {
                UI.Warn("The reset email could not be sent. Check the SMTP settings and try again. " + ex.Message);
            }
            catch (FormatException ex)
            {
                UI.Warn("The reset email address is invalid: " + ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                UI.Warn("The reset email could not be sent. Check the SMTP settings and try again. " + ex.Message);
            }
            finally
            {
                sendCodeButton.Enabled = true;
            }
        }

        void ResetPassword()
        {
            if (resetEmail == null || resetCodeHash == null || DateTime.UtcNow > resetExpiresAt
                || !FixedTimeCodeMatch(codeBox.Text.Trim(), resetCodeHash))
            {
                failedAttempts++;
                if (failedAttempts >= 5) resetCodeHash = null;
                UI.Warn("The reset code is invalid or expired. Request a new code and try again.");
                return;
            }

            if (passwordBox.Text.Length < 6)
            {
                UI.Warn("Password must be at least 6 characters.");
                return;
            }
            if (passwordBox.Text != confirmBox.Text)
            {
                UI.Warn("The two passwords are not the same.");
                return;
            }

            User user = Db.All.Users.FirstOrDefault(u => !string.IsNullOrWhiteSpace(u.Email)
                && string.Equals(u.Email.Trim(), resetEmail, StringComparison.OrdinalIgnoreCase));
            if (user == null)
            {
                resetCodeHash = null;
                UI.Warn("The account could not be found. Request a new reset code.");
                return;
            }

            string oldPassword = user.Password;
            user.Password = Db.Hash(passwordBox.Text);
            if (!Db.Save())
            {
                user.Password = oldPassword;
                return;
            }

            resetCodeHash = null;
            UI.Info("Your password has been reset. You can now sign in with your new password.");
            Close();
        }

        static string HashResetCode(string code)
        {
            return Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(code)));
        }

        static bool FixedTimeCodeMatch(string code, string expectedHash)
        {
            if (string.IsNullOrEmpty(expectedHash)) return false;
            byte[] actual = Encoding.UTF8.GetBytes(HashResetCode(code));
            byte[] expected = Encoding.UTF8.GetBytes(expectedHash);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
    }

    public class EmailSettingsForm : Form
    {
        readonly TextBox fromBox, hostBox, portBox, usernameBox, passwordBox;
        readonly CheckBox sslBox;

        public EmailSettingsForm()
        {
            Text = "Outgoing email settings";
            ClientSize = new Size(400, 535);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            Font = new Font("Segoe UI", 10);
            UI.ApplyStudyBackground(this);

            fromBox = UI.MakeText(25, 40, 350);
            hostBox = UI.MakeText(25, 110, 350);
            portBox = UI.MakeText(25, 180, 90);
            usernameBox = UI.MakeText(25, 250, 350);
            passwordBox = UI.MakeText(25, 320, 350);
            passwordBox.UseSystemPasswordChar = true;
            sslBox = new CheckBox { Text = "Use SSL/TLS (recommended)", Left = 25, Top = 360, AutoSize = true, Checked = true };
            var info = UI.MakeLabel("Gmail: smtp.gmail.com, port 587. Use a Google App Password, not your normal password.", 25, 390);
            info.MaximumSize = new Size(350, 40);
            var saveButton = UI.MakeButton("Save settings", 25, 440, 350, (s, e) => SaveSettings());
            var cancelButton = UI.MakeButton("Cancel", 25, 480, 350, (s, e) => Close());

            Controls.AddRange(new Control[] {
                UI.MakeLabel("Sender email address", 25, 15), fromBox,
                UI.MakeLabel("SMTP server", 25, 85), hostBox,
                UI.MakeLabel("SMTP port", 25, 155), portBox,
                UI.MakeLabel("SMTP username (usually sender email)", 25, 225), usernameBox,
                UI.MakeLabel("SMTP password / app password", 25, 295), passwordBox,
                sslBox, info, saveButton, cancelButton
            });

            PasswordRecoveryEmail.Settings saved = PasswordRecoveryEmail.LoadSavedSettings();
            if (saved != null)
            {
                fromBox.Text = saved.From;
                hostBox.Text = saved.Host;
                portBox.Text = saved.Port.ToString();
                usernameBox.Text = saved.Username;
                passwordBox.Text = saved.Password;
                sslBox.Checked = saved.EnableSsl;
            }
            else
            {
                hostBox.Text = "smtp.gmail.com";
                portBox.Text = "587";
            }
        }

        void SaveSettings()
        {
            int port;
            if (!int.TryParse(portBox.Text.Trim(), out port) || port < 1 || port > 65535)
            {
                UI.Warn("Enter a valid SMTP port from 1 to 65535.");
                return;
            }
            if (string.IsNullOrWhiteSpace(hostBox.Text) || string.IsNullOrWhiteSpace(fromBox.Text))
            {
                UI.Warn("Enter the sender email address and SMTP server.");
                return;
            }
            if (string.IsNullOrWhiteSpace(usernameBox.Text) != string.IsNullOrWhiteSpace(passwordBox.Text))
            {
                UI.Warn("Enter both the SMTP username and password, or leave both empty if your server needs no login.");
                return;
            }

            try
            {
                new MailAddress(fromBox.Text.Trim());
                PasswordRecoveryEmail.SaveSettings(new PasswordRecoveryEmail.Settings {
                    Host = hostBox.Text.Trim(), From = fromBox.Text.Trim(), Port = port,
                    Username = usernameBox.Text.Trim(), Password = passwordBox.Text, EnableSsl = sslBox.Checked
                });
                UI.Info("Email settings saved securely on this Windows account.");
                Close();
            }
            catch (FormatException ex)
            {
                UI.Warn("Enter a valid sender email address: " + ex.Message);
            }
            catch (IOException ex)
            {
                UI.Warn("Could not save email settings: " + ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                UI.Warn("Could not save email settings: " + ex.Message);
            }
            catch (Win32Exception ex)
            {
                UI.Warn("Windows could not protect the email settings: " + ex.Message);
            }
        }
    }

    static class PasswordRecoveryEmail
    {
        public sealed class Settings
        {
            public string Host, From, Username, Password;
            public int Port;
            public bool EnableSsl;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct DataBlob
        {
            public int Length;
            public IntPtr Data;
        }

        static string SettingsPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QuizApp", "smtp-settings.dat"); }
        }

        public static Settings GetSettings()
        {
            string host = Environment.GetEnvironmentVariable("QUIZAPP_SMTP_HOST");
            string from = Environment.GetEnvironmentVariable("QUIZAPP_SMTP_FROM");
            if (string.IsNullOrWhiteSpace(host) && string.IsNullOrWhiteSpace(from))
            {
                Settings saved = LoadSavedSettings();
                if (saved == null)
                    throw new InvalidOperationException("Set up an email sender first: choose Email settings, then enter your SMTP details. For Gmail, use a Google App Password.");
                return saved;
            }

            string portValue = Environment.GetEnvironmentVariable("QUIZAPP_SMTP_PORT");
            string username = Environment.GetEnvironmentVariable("QUIZAPP_SMTP_USERNAME");
            string password = Environment.GetEnvironmentVariable("QUIZAPP_SMTP_PASSWORD");
            string sslValue = Environment.GetEnvironmentVariable("QUIZAPP_SMTP_SSL");
            if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(from))
                throw new InvalidOperationException("Both QUIZAPP_SMTP_HOST and QUIZAPP_SMTP_FROM must be configured.");

            int port = 587;
            if (!string.IsNullOrWhiteSpace(portValue) && (!int.TryParse(portValue, out port) || port < 1 || port > 65535))
                throw new InvalidOperationException("QUIZAPP_SMTP_PORT must be a valid port number from 1 to 65535.");

            bool enableSsl = true;
            if (!string.IsNullOrWhiteSpace(sslValue) && !bool.TryParse(sslValue, out enableSsl))
                throw new InvalidOperationException("QUIZAPP_SMTP_SSL must be true or false.");
            if (string.IsNullOrWhiteSpace(username) != string.IsNullOrWhiteSpace(password))
                throw new InvalidOperationException("Set both QUIZAPP_SMTP_USERNAME and QUIZAPP_SMTP_PASSWORD, or leave both empty.");

            new MailAddress(from);
            return new Settings { Host = host, From = from, Port = port, Username = username, Password = password, EnableSsl = enableSsl };
        }

        public static Settings LoadSavedSettings()
        {
            if (!File.Exists(SettingsPath)) return null;
            try
            {
                string[] values = Encoding.UTF8.GetString(Unprotect(File.ReadAllBytes(SettingsPath))).Split('\n');
                if (values.Length != 6 || !int.TryParse(values[1], out int port) || !bool.TryParse(values[5], out bool enableSsl))
                    throw new InvalidOperationException("Saved SMTP settings are damaged. Open Email settings and save them again.");
                return new Settings { Host = values[0], Port = port, From = values[2], Username = values[3], Password = values[4], EnableSsl = enableSsl };
            }
            catch (CryptographicException ex)
            {
                throw new InvalidOperationException("Saved SMTP settings could not be decrypted for this Windows account. Open Email settings and save them again.", ex);
            }
            catch (Win32Exception ex)
            {
                throw new InvalidOperationException("Windows could not read the protected SMTP settings. Open Email settings and save them again.", ex);
            }
            catch (IOException ex)
            {
                throw new InvalidOperationException("Could not read the saved SMTP settings: " + ex.Message, ex);
            }
            catch (UnauthorizedAccessException ex)
            {
                throw new InvalidOperationException("Windows denied access to the saved SMTP settings: " + ex.Message, ex);
            }
        }

        public static void SaveSettings(Settings settings)
        {
            string value = string.Join("\n", settings.Host, settings.Port, settings.From, settings.Username ?? "", settings.Password ?? "", settings.EnableSsl);
            byte[] protectedData = Protect(Encoding.UTF8.GetBytes(value));
            string directory = Path.GetDirectoryName(SettingsPath);
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(SettingsPath, protectedData);
        }

        static DataBlob CreateBlob(byte[] data)
        {
            IntPtr memory = Marshal.AllocHGlobal(data.Length);
            Marshal.Copy(data, 0, memory, data.Length);
            return new DataBlob { Length = data.Length, Data = memory };
        }

        static byte[] Protect(byte[] data)
        {
            DataBlob input = CreateBlob(data);
            DataBlob output = new DataBlob();
            try
            {
                if (!CryptProtectData(ref input, null, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out output))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                byte[] result = new byte[output.Length];
                Marshal.Copy(output.Data, result, 0, result.Length);
                return result;
            }
            finally
            {
                Marshal.FreeHGlobal(input.Data);
                if (output.Data != IntPtr.Zero) LocalFree(output.Data);
            }
        }

        static byte[] Unprotect(byte[] data)
        {
            DataBlob input = CreateBlob(data);
            DataBlob output = new DataBlob();
            IntPtr description = IntPtr.Zero;
            try
            {
                if (!CryptUnprotectData(ref input, out description, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out output))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                byte[] result = new byte[output.Length];
                Marshal.Copy(output.Data, result, 0, result.Length);
                return result;
            }
            finally
            {
                Marshal.FreeHGlobal(input.Data);
                if (output.Data != IntPtr.Zero) LocalFree(output.Data);
                if (description != IntPtr.Zero) LocalFree(description);
            }
        }

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool CryptProtectData(ref DataBlob input, string description, IntPtr entropy, IntPtr reserved,
                                            IntPtr prompt, uint flags, out DataBlob output);

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool CryptUnprotectData(ref DataBlob input, out IntPtr description, IntPtr entropy, IntPtr reserved,
                                              IntPtr prompt, uint flags, out DataBlob output);

        [DllImport("kernel32.dll")]
        static extern IntPtr LocalFree(IntPtr memory);

        public static async Task SendAsync(Settings settings, string recipient, string code)
        {
            using (var message = new MailMessage(settings.From, recipient))
            {
                message.Subject = "Quiz App password reset code";
                message.Body = "Your Quiz App password reset code is: " + code
                    + Environment.NewLine + Environment.NewLine
                    + "This code expires in 10 minutes. If you did not request a password reset, ignore this email.";

                using (var client = new SmtpClient(settings.Host, settings.Port))
                {
                    client.EnableSsl = settings.EnableSsl;
                    if (!string.IsNullOrWhiteSpace(settings.Username))
                        client.Credentials = new NetworkCredential(settings.Username, settings.Password);
                    await client.SendMailAsync(message);
                }
            }
        }
    }

    public class RegisterForm : Form
    {
        TextBox nameBox, userBox, emailBox, passBox, confirmBox;

        public RegisterForm()
        {
            Text = "Create account";
            ClientSize = new Size(400, 565);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            BackColor = UI.Page;
            Font = new Font("Segoe UI", 10);
            UI.ApplyStudyBackground(this);

            var hero = UI.MakeHeroBanner("Create your account", "Join your class and start learning", 110);
            hero.Dock = DockStyle.Top;
            nameBox = UI.MakeText(40, 150, 320);
            userBox = UI.MakeText(40, 205, 320);
            emailBox = UI.MakeText(40, 260, 320);
            passBox = UI.MakeText(40, 315, 320);
            confirmBox = UI.MakeText(40, 370, 320);
            passBox.UseSystemPasswordChar = true;
            confirmBox.UseSystemPasswordChar = true;

            Controls.AddRange(new Control[] {
                hero, UI.MakeLabel("Full name", 40, 125), nameBox, UI.MakeLabel("Username", 40, 180), userBox,
                UI.MakeLabel("Email", 40, 235), emailBox, UI.MakeLabel("Password (6+ characters)", 40, 290), passBox,
                UI.MakeLabel("Confirm password", 40, 345), confirmBox,
                UI.MakeLabel("New accounts are Student accounts.", 40, 415),
                UI.MakeButton("Register", 40, 450, 320, (s, e) => DoRegister()),
                UI.MakeButton("Cancel", 40, 492, 320, (s, e) => Close()) });
        }

        void DoRegister()
        {
            string error = Db.CheckUser(nameBox.Text, userBox.Text.Trim(), emailBox.Text.Trim(), passBox.Text, true, null);
            if (error == null && passBox.Text != confirmBox.Text) error = "The two passwords are not the same.";
            if (error != null) { UI.Warn(error); return; }

            Db.All.Users.Add(new User { Name = nameBox.Text.Trim(), Username = userBox.Text.Trim(), Email = emailBox.Text.Trim(),
                                        Password = Db.Hash(passBox.Text), Role = "Student" });
            if (!Db.Save()) return;
            UI.Info("Account created. You can login now.");
            Close();
        }
    }
}
