using System;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;

namespace QuizApp
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            try
            {
                Db.Start();
            }
            catch (SqlException ex)
            {
                MessageBox.Show("The quiz database could not be opened. Install SQL Server Express or set QUIZAPP_SQL_CONNECTION_STRING to a SQL Server connection string.\n\n" + ex.Message,
                    "Database connection error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(ex.Message, "Database initialization error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            while (true)
            {
                var login = new LoginForm();
                if (login.ShowDialog() != DialogResult.OK) break;

                var main = new MainForm();
                Application.Run(main);
                if (!main.LoggedOut) break;
            }
        }
    }
}
