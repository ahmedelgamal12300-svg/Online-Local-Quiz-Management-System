using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using Microsoft.Data.SqlClient;

namespace QuizApp
{
    public sealed class SqlServerStorage : IStorage
    {
        const string DatabaseName = "QuizManagement";
        readonly string connectionString;
        Data lastSaved;

        public SqlServerStorage()
        {
            string configured = Environment.GetEnvironmentVariable("QUIZAPP_SQL_CONNECTION_STRING");
            string value = string.IsNullOrWhiteSpace(configured)
                ? "Data Source=.\\SQLEXPRESS;Integrated Security=True;TrustServerCertificate=True;Encrypt=False;"
                : configured;
            var builder = new SqlConnectionStringBuilder(value) { InitialCatalog = DatabaseName };
            connectionString = builder.ConnectionString;
        }

        public Data Load()
        {
            EnsureDatabase();
            using (var connection = OpenConnection())
            {
                var loaded = new Data();
                using (var command = new SqlCommand("SELECT Username, Name, Email, PasswordHash, Role FROM dbo.Users ORDER BY Username;", connection))
                using (SqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        loaded.Users.Add(new User
                        {
                            Username = reader.GetString(0),
                            Name = reader.GetString(1),
                            Email = reader.GetString(2),
                            Password = reader.GetString(3),
                            Role = reader.GetString(4)
                        });
                    }
                }

                using (var command = new SqlCommand("SELECT Username, Subject FROM dbo.UserSubjects ORDER BY Username, Subject;", connection))
                using (SqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        User user = loaded.Users.FirstOrDefault(item => item.Username == reader.GetString(0));
                        if (user != null) user.Subjects.Add(reader.GetString(1));
                    }
                }

                using (var command = new SqlCommand("SELECT QuizId, Title, Description, Subject, Minutes, Available FROM dbo.Quizzes ORDER BY QuizId;", connection))
                using (SqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        loaded.Quizzes.Add(new Quiz
                        {
                            Id = reader.GetInt32(0),
                            Title = reader.GetString(1),
                            Description = ReadNullableString(reader, 2),
                            Subject = ReadNullableString(reader, 3),
                            Minutes = reader.GetInt32(4),
                            Available = reader.GetBoolean(5)
                        });
                    }
                }

                using (var command = new SqlCommand("SELECT QuestionId, QuizId, Type, Text, Correct, Answer, Marks FROM dbo.Questions ORDER BY QuestionId;", connection))
                using (SqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        loaded.Questions.Add(new Question
                        {
                            Id = reader.GetInt32(0),
                            QuizId = reader.GetInt32(1),
                            Type = reader.GetString(2),
                            Text = reader.GetString(3),
                            Correct = reader.GetInt32(4),
                            Answer = ReadNullableString(reader, 5),
                            Marks = reader.GetInt32(6)
                        });
                    }
                }

                using (var command = new SqlCommand("SELECT QuestionId, OptionText FROM dbo.QuestionOptions ORDER BY QuestionId, OptionOrder;", connection))
                using (SqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        Question question = loaded.Questions.FirstOrDefault(item => item.Id == reader.GetInt32(0));
                        if (question != null) question.Options.Add(reader.GetString(1));
                    }
                }

                using (var command = new SqlCommand("SELECT Username, Student, QuizId, QuizTitle, Score, Total, CorrectCount, WrongCount, TakenAt FROM dbo.Results ORDER BY TakenAt DESC, ResultId DESC;", connection))
                using (SqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        loaded.Results.Add(new Result
                        {
                            Username = ReadNullableString(reader, 0),
                            Student = reader.GetString(1),
                            QuizId = reader.IsDBNull(2) ? 0 : reader.GetInt32(2),
                            QuizTitle = reader.GetString(3),
                            Score = reader.GetInt32(4),
                            Total = reader.GetInt32(5),
                            CorrectCount = reader.GetInt32(6),
                            WrongCount = reader.GetInt32(7),
                            Date = reader.GetDateTime(8)
                        });
                    }
                }

                using (var command = new SqlCommand("SELECT StateValue FROM dbo.AppState WHERE StateName = N'NextId';", connection))
                {
                    object value = command.ExecuteScalar();
                    loaded.NextId = value == null || value == DBNull.Value ? 1 : Convert.ToInt32(value);
                }

                int maximumId = loaded.Quizzes.Select(quiz => quiz.Id)
                    .Concat(loaded.Questions.Select(question => question.Id)).DefaultIfEmpty(0).Max();
                loaded.NextId = Math.Max(loaded.NextId, maximumId + 1);

                if (loaded.Users.Count == 0)
                {
                    Data legacy = new LocalStorage().Load();
                    lastSaved = new Data();
                    return legacy;
                }

                lastSaved = Copy(loaded);
                return loaded;
            }
        }

        public void Save(Data data)
        {
            EnsureDatabase();
            using (var connection = OpenConnection())
            using (SqlTransaction transaction = connection.BeginTransaction())
            {
                try
                {
                    Execute(connection, transaction, "DELETE FROM dbo.Results;");
                    Execute(connection, transaction, "DELETE FROM dbo.QuestionOptions;");
                    Execute(connection, transaction, "DELETE FROM dbo.UserSubjects;");

                    foreach (User user in data.Users)
                    {
                        int affected = Execute(connection, transaction,
                            "UPDATE dbo.Users SET Name = @Name, Email = @Email, PasswordHash = @PasswordHash, Role = @Role WHERE Username = @Username;",
                            Parameter("@Name", SqlDbType.NVarChar, user.Name, 120),
                            Parameter("@Email", SqlDbType.NVarChar, user.Email, 254),
                            Parameter("@PasswordHash", SqlDbType.NVarChar, user.Password, 128),
                            Parameter("@Role", SqlDbType.NVarChar, user.Role, 20),
                            Parameter("@Username", SqlDbType.NVarChar, user.Username, 20));
                        if (affected == 0)
                        {
                            Execute(connection, transaction,
                                "INSERT INTO dbo.Users (Username, Name, Email, PasswordHash, Role) VALUES (@Username, @Name, @Email, @PasswordHash, @Role);",
                                Parameter("@Username", SqlDbType.NVarChar, user.Username, 20),
                                Parameter("@Name", SqlDbType.NVarChar, user.Name, 120),
                                Parameter("@Email", SqlDbType.NVarChar, user.Email, 254),
                                Parameter("@PasswordHash", SqlDbType.NVarChar, user.Password, 128),
                                Parameter("@Role", SqlDbType.NVarChar, user.Role, 20));
                        }
                    }

                    foreach (Quiz quiz in data.Quizzes)
                    {
                        int affected = Execute(connection, transaction,
                            "UPDATE dbo.Quizzes SET Title = @Title, Description = @Description, Subject = @Subject, Minutes = @Minutes, Available = @Available WHERE QuizId = @QuizId;",
                            Parameter("@Title", SqlDbType.NVarChar, quiz.Title, 150),
                            Parameter("@Description", SqlDbType.NVarChar, quiz.Description, -1),
                            Parameter("@Subject", SqlDbType.NVarChar, quiz.Subject, 100),
                            Parameter("@Minutes", SqlDbType.Int, quiz.Minutes),
                            Parameter("@Available", SqlDbType.Bit, quiz.Available),
                            Parameter("@QuizId", SqlDbType.Int, quiz.Id));
                        if (affected == 0)
                        {
                            Execute(connection, transaction,
                                "INSERT INTO dbo.Quizzes (QuizId, Title, Description, Subject, Minutes, Available) VALUES (@QuizId, @Title, @Description, @Subject, @Minutes, @Available);",
                                Parameter("@QuizId", SqlDbType.Int, quiz.Id),
                                Parameter("@Title", SqlDbType.NVarChar, quiz.Title, 150),
                                Parameter("@Description", SqlDbType.NVarChar, quiz.Description, -1),
                                Parameter("@Subject", SqlDbType.NVarChar, quiz.Subject, 100),
                                Parameter("@Minutes", SqlDbType.Int, quiz.Minutes),
                                Parameter("@Available", SqlDbType.Bit, quiz.Available));
                        }
                    }

                    foreach (Question question in data.Questions)
                    {
                        int affected = Execute(connection, transaction,
                            "UPDATE dbo.Questions SET QuizId = @QuizId, Type = @Type, Text = @Text, Correct = @Correct, Answer = @Answer, Marks = @Marks WHERE QuestionId = @QuestionId;",
                            Parameter("@QuizId", SqlDbType.Int, question.QuizId),
                            Parameter("@Type", SqlDbType.NVarChar, question.Type, 30),
                            Parameter("@Text", SqlDbType.NVarChar, question.Text, -1),
                            Parameter("@Correct", SqlDbType.Int, question.Correct),
                            Parameter("@Answer", SqlDbType.NVarChar, question.Answer, -1),
                            Parameter("@Marks", SqlDbType.Int, question.Marks),
                            Parameter("@QuestionId", SqlDbType.Int, question.Id));
                        if (affected == 0)
                        {
                            Execute(connection, transaction,
                                "INSERT INTO dbo.Questions (QuestionId, QuizId, Type, Text, Correct, Answer, Marks) VALUES (@QuestionId, @QuizId, @Type, @Text, @Correct, @Answer, @Marks);",
                                Parameter("@QuestionId", SqlDbType.Int, question.Id),
                                Parameter("@QuizId", SqlDbType.Int, question.QuizId),
                                Parameter("@Type", SqlDbType.NVarChar, question.Type, 30),
                                Parameter("@Text", SqlDbType.NVarChar, question.Text, -1),
                                Parameter("@Correct", SqlDbType.Int, question.Correct),
                                Parameter("@Answer", SqlDbType.NVarChar, question.Answer, -1),
                                Parameter("@Marks", SqlDbType.Int, question.Marks));
                        }
                    }

                    foreach (User user in data.Users)
                    {
                        foreach (string subject in (user.Subjects ?? new List<string>()).Distinct(StringComparer.OrdinalIgnoreCase))
                        {
                            Execute(connection, transaction,
                                "INSERT INTO dbo.UserSubjects (Username, Subject) VALUES (@Username, @Subject);",
                                Parameter("@Username", SqlDbType.NVarChar, user.Username, 20),
                                Parameter("@Subject", SqlDbType.NVarChar, subject, 100));
                        }
                    }

                    foreach (Question question in data.Questions)
                    {
                        List<string> options = question.Options ?? new List<string>();
                        for (int index = 0; index < options.Count; index++)
                        {
                            Execute(connection, transaction,
                                "INSERT INTO dbo.QuestionOptions (QuestionId, OptionOrder, OptionText) VALUES (@QuestionId, @OptionOrder, @OptionText);",
                                Parameter("@QuestionId", SqlDbType.Int, question.Id),
                                Parameter("@OptionOrder", SqlDbType.Int, index),
                                Parameter("@OptionText", SqlDbType.NVarChar, options[index], 500));
                        }
                    }

                    foreach (Result result in data.Results)
                    {
                        object username = data.Users.Any(user => user.Username == result.Username) ? (object)result.Username : DBNull.Value;
                        object quizId = data.Quizzes.Any(quiz => quiz.Id == result.QuizId) ? (object)result.QuizId : DBNull.Value;
                        Execute(connection, transaction,
                            "INSERT INTO dbo.Results (Username, Student, QuizId, QuizTitle, Score, Total, CorrectCount, WrongCount, TakenAt) VALUES (@Username, @Student, @QuizId, @QuizTitle, @Score, @Total, @CorrectCount, @WrongCount, @TakenAt);",
                            Parameter("@Username", SqlDbType.NVarChar, username, 20),
                            Parameter("@Student", SqlDbType.NVarChar, result.Student, 120),
                            Parameter("@QuizId", SqlDbType.Int, quizId),
                            Parameter("@QuizTitle", SqlDbType.NVarChar, result.QuizTitle, 150),
                            Parameter("@Score", SqlDbType.Int, result.Score),
                            Parameter("@Total", SqlDbType.Int, result.Total),
                            Parameter("@CorrectCount", SqlDbType.Int, result.CorrectCount),
                            Parameter("@WrongCount", SqlDbType.Int, result.WrongCount),
                            Parameter("@TakenAt", SqlDbType.DateTime2, result.Date));
                    }

                    foreach (Question question in lastSaved == null ? Enumerable.Empty<Question>() : lastSaved.Questions.Where(old => data.Questions.All(current => current.Id != old.Id)))
                    {
                        Execute(connection, transaction, "DELETE FROM dbo.Questions WHERE QuestionId = @QuestionId;",
                            Parameter("@QuestionId", SqlDbType.Int, question.Id));
                    }
                    foreach (User user in lastSaved == null ? Enumerable.Empty<User>() : lastSaved.Users.Where(old => data.Users.All(current => current.Username != old.Username)))
                    {
                        Execute(connection, transaction, "DELETE FROM dbo.Users WHERE Username = @Username;",
                            Parameter("@Username", SqlDbType.NVarChar, user.Username, 20));
                    }
                    foreach (Quiz quiz in lastSaved == null ? Enumerable.Empty<Quiz>() : lastSaved.Quizzes.Where(old => data.Quizzes.All(current => current.Id != old.Id)))
                    {
                        Execute(connection, transaction, "DELETE FROM dbo.Quizzes WHERE QuizId = @QuizId;",
                            Parameter("@QuizId", SqlDbType.Int, quiz.Id));
                    }

                    Execute(connection, transaction, "DELETE FROM dbo.AppState WHERE StateName = N'NextId';");
                    Execute(connection, transaction,
                        "INSERT INTO dbo.AppState (StateName, StateValue) VALUES (N'NextId', @NextId);",
                        Parameter("@NextId", SqlDbType.Int, data.NextId));

                    transaction.Commit();
                    lastSaved = Copy(data);
                }
                catch
                {
                    transaction.Rollback();
                    throw;
                }
            }
        }

        public DataTable LoadQuizTable(string search, string subject)
        {
            EnsureDatabase();
            var table = new DataTable();
            using (var connection = OpenConnection())
            using (var command = new SqlCommand(
                "SELECT q.QuizId AS [ID], q.Title, q.Subject, q.Description, q.Minutes, q.Available, "
                + "(SELECT COUNT(*) FROM dbo.Questions AS question WHERE question.QuizId = q.QuizId) AS [Question Count] "
                + "FROM dbo.Quizzes AS q WHERE (@Search = N'' OR q.Title LIKE N'%' + @Search + N'%' "
                + "OR q.Subject LIKE N'%' + @Search + N'%' OR q.Description LIKE N'%' + @Search + N'%') "
                + "AND (@Subject = N'' OR q.Subject = @Subject) ORDER BY q.Title;", connection))
            using (var adapter = new SqlDataAdapter(command))
            {
                command.Parameters.Add("@Search", SqlDbType.NVarChar, 150).Value = (search ?? "").Trim();
                command.Parameters.Add("@Subject", SqlDbType.NVarChar, 100).Value = subject ?? "";
                adapter.Fill(table);
            }
            return table;
        }

        public int GetScalarCount(string query)
        {
            EnsureDatabase();
            using (var connection = OpenConnection())
            using (var command = new SqlCommand(query, connection))
                return Convert.ToInt32(command.ExecuteScalar());
        }

        void EnsureDatabase()
        {
            var masterBuilder = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "master" };
            using (var connection = new SqlConnection(masterBuilder.ConnectionString))
            using (var command = new SqlCommand(
                "IF DB_ID(N'QuizManagement') IS NULL CREATE DATABASE [QuizManagement];", connection))
            {
                connection.Open();
                command.ExecuteNonQuery();
            }

            using (var connection = OpenConnection())
            using (var command = new SqlCommand(Schema, connection))
                command.ExecuteNonQuery();
        }

        SqlConnection OpenConnection()
        {
            var connection = new SqlConnection(connectionString);
            connection.Open();
            return connection;
        }

        static int Execute(SqlConnection connection, SqlTransaction transaction, string query, params SqlParameter[] parameters)
        {
            using (var command = new SqlCommand(query, connection, transaction))
            {
                command.Parameters.AddRange(parameters);
                return command.ExecuteNonQuery();
            }
        }

        static SqlParameter Parameter(string name, SqlDbType type, object value, int size = 0)
        {
            SqlParameter parameter = size == 0
                ? new SqlParameter(name, type)
                : new SqlParameter(name, type, size);
            parameter.Value = value ?? DBNull.Value;
            return parameter;
        }

        static string ReadNullableString(SqlDataReader reader, int ordinal)
        {
            return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
        }

        static Data Copy(Data source)
        {
            return new Data
            {
                NextId = source.NextId,
                Users = source.Users.Select(user => new User
                {
                    Name = user.Name,
                    Username = user.Username,
                    Email = user.Email,
                    Password = user.Password,
                    Role = user.Role,
                    Subjects = new List<string>(user.Subjects ?? new List<string>())
                }).ToList(),
                Quizzes = source.Quizzes.Select(quiz => new Quiz
                {
                    Id = quiz.Id,
                    Title = quiz.Title,
                    Description = quiz.Description,
                    Subject = quiz.Subject,
                    Minutes = quiz.Minutes,
                    Available = quiz.Available
                }).ToList(),
                Questions = source.Questions.Select(question => new Question
                {
                    Id = question.Id,
                    QuizId = question.QuizId,
                    Type = question.Type,
                    Text = question.Text,
                    Correct = question.Correct,
                    Answer = question.Answer,
                    Marks = question.Marks,
                    Options = new List<string>(question.Options ?? new List<string>())
                }).ToList(),
                Results = source.Results.Select(result => new Result
                {
                    Username = result.Username,
                    Student = result.Student,
                    QuizId = result.QuizId,
                    QuizTitle = result.QuizTitle,
                    Score = result.Score,
                    Total = result.Total,
                    CorrectCount = result.CorrectCount,
                    WrongCount = result.WrongCount,
                    Date = result.Date
                }).ToList()
            };
        }

        const string Schema = @"
IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Users (
        Username nvarchar(20) NOT NULL PRIMARY KEY,
        Name nvarchar(120) NOT NULL,
        Email nvarchar(254) NOT NULL UNIQUE,
        PasswordHash nvarchar(128) NOT NULL,
        Role nvarchar(20) NOT NULL CHECK (Role IN (N'Student', N'Teacher'))
    );
END;
IF OBJECT_ID(N'dbo.Quizzes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Quizzes (
        QuizId int NOT NULL PRIMARY KEY,
        Title nvarchar(150) NOT NULL,
        Description nvarchar(max) NULL,
        Subject nvarchar(100) NOT NULL,
        Minutes int NOT NULL CHECK (Minutes > 0),
        Available bit NOT NULL
    );
END;
IF OBJECT_ID(N'dbo.Questions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Questions (
        QuestionId int NOT NULL PRIMARY KEY,
        QuizId int NOT NULL,
        Type nvarchar(30) NOT NULL,
        Text nvarchar(max) NOT NULL,
        Correct int NOT NULL,
        Answer nvarchar(max) NULL,
        Marks int NOT NULL CHECK (Marks > 0),
        CONSTRAINT FK_Questions_Quizzes FOREIGN KEY (QuizId) REFERENCES dbo.Quizzes(QuizId)
    );
END;
IF OBJECT_ID(N'dbo.QuestionOptions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.QuestionOptions (
        QuestionId int NOT NULL,
        OptionOrder int NOT NULL,
        OptionText nvarchar(500) NOT NULL,
        CONSTRAINT PK_QuestionOptions PRIMARY KEY (QuestionId, OptionOrder),
        CONSTRAINT FK_QuestionOptions_Questions FOREIGN KEY (QuestionId) REFERENCES dbo.Questions(QuestionId) ON DELETE CASCADE
    );
END;
IF OBJECT_ID(N'dbo.UserSubjects', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.UserSubjects (
        Username nvarchar(20) NOT NULL,
        Subject nvarchar(100) NOT NULL,
        CONSTRAINT PK_UserSubjects PRIMARY KEY (Username, Subject),
        CONSTRAINT FK_UserSubjects_Users FOREIGN KEY (Username) REFERENCES dbo.Users(Username) ON DELETE CASCADE
    );
END;
IF OBJECT_ID(N'dbo.Results', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Results (
        ResultId int IDENTITY(1,1) NOT NULL PRIMARY KEY,
        Username nvarchar(20) NULL,
        Student nvarchar(120) NOT NULL,
        QuizId int NULL,
        QuizTitle nvarchar(150) NOT NULL,
        Score int NOT NULL,
        Total int NOT NULL CHECK (Total >= 0),
        CorrectCount int NOT NULL,
        WrongCount int NOT NULL,
        TakenAt datetime2 NOT NULL,
        CONSTRAINT FK_Results_Users FOREIGN KEY (Username) REFERENCES dbo.Users(Username) ON DELETE SET NULL,
        CONSTRAINT FK_Results_Quizzes FOREIGN KEY (QuizId) REFERENCES dbo.Quizzes(QuizId) ON DELETE SET NULL
    );
END;
IF OBJECT_ID(N'dbo.AppState', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AppState (
        StateName nvarchar(50) NOT NULL PRIMARY KEY,
        StateValue int NOT NULL
    );
END;";
    }
}
