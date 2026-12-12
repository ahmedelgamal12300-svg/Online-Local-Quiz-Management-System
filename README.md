<div align="center">
  <h1>Quiz Management System</h1>
  <p><strong>A desktop quiz and assessment platform</strong></p>
  <p>Built with C# · .NET 8 · Windows Forms · SQL Server · TCP networking</p>
</div>

---

## About the Project
## A. Problem Definition and Requirements

Quiz Management System (QuizApp) is a Windows desktop application for creating, taking, and reporting on quizzes. Teachers can manage quizzes, questions, and users, review performance reports, and export results to CSV. Students can select subjects, take available quizzes, and review their results.
### Project Name

**Quiz Management System (QuizApp)**

### Project Description

QuizApp is a Windows desktop application for authoring, taking, and reviewing quizzes. Teachers manage quiz content and users, monitor results, and export reports; students choose subjects, complete timed quizzes, and review their scores.

### Problem Definition

Managing assessments with separate, manual processes makes it difficult to maintain quiz content, deliver consistent tests, and track student performance. QuizApp brings these activities together in one desktop application backed by SQL Server, with an optional TCP channel for sharing text-based quiz updates between running instances.

### Project Objectives

- Provide teachers with a centralized way to create and maintain quizzes, questions, subjects, and user accounts.
- Let students find eligible quizzes, complete timed assessments, and review their results.
- Store assessment data and provide performance summaries and CSV exports.
- Demonstrate asynchronous client/server communication for quiz updates over a local network.

### Target Users and Main Actors

- **Teachers:** create and manage quizzes/questions and user accounts, review reports, and broadcast updates.
- **Students:** choose study subjects, take available quizzes, and review completed results.
- **Beneficiaries:** educational institutions and instructors who need a small desktop tool for administering and tracking assessments.

### Main Functional Requirements

- Authenticate users and support account registration and password recovery.
- Provide role-specific teacher and student screens.
- Create, update, delete, search, and filter quizzes and questions; support multiple-choice, true/false, short-answer, and multiple-answer questions.
- Let students choose subjects, take available timed quizzes, submit answers, and review results.
- Record results and show quiz/student performance reports; export results to CSV.
- Start and stop a TCP server, connect clients, exchange quiz-update messages, and broadcast teacher updates.

> Developed as an academic project associated with **Misr University for Science and Technology (MUST)**.

## At a Glance

| Requirement | Details |
|:--|:--|
| **Platform** | Windows 10 or later |
| **Runtime / SDK** | .NET 8 |
| **Database** | SQL Server; database and schema are initialized by the application |
| **Network** | TCP quiz updates; default port `5055` |
| **Project** | `QuizApp/QuizApp.csproj` |

## Contents

- [Features](#features)
- [A. Problem Definition and Requirements](#a-problem-definition-and-requirements)
- [B. Technical Documentation](#b-technical-documentation)
- [Project Modules and Features](#project-modules-and-features)
- [Technologies Used](#technologies-used)
- [Build and Run](#build-and-run)
- [Database Setup](#database-setup)
- [Sample Accounts](#sample-accounts)
- [Network Guide](#network-guide)
- [Multithreading](#multithreading)
- [Network Features](#network-features)
- [Limitations](#limitations)

## Features
## B. Technical Documentation

### Project Modules and Features

| For teachers | For students |
| Module | Main features |
|:--|:--|
| Create and manage quizzes and questions | Choose study subjects |
| Manage student and teacher accounts | Take available quizzes with a timer |
| View quiz and student performance reports | Review quiz results and progress charts |
| Export results to CSV | View completed quiz results |
| **Authentication and accounts** | Sign-in, registration, role-based access, password changes, and password recovery by email |
| **Quiz and question management** | Teacher authoring and maintenance of quizzes and multiple question types |
| **Student assessment** | Subject selection, timed quiz-taking, answer submission, and result review |
| **Results and reports** | Result history, performance summaries/charts, and cancellable CSV export |
| **Database** | SQL Server persistence for users, subjects, quizzes, questions, options, results, and application state |
| **Network** | TCP server/client consoles for sending and broadcasting quiz-update text between instances |
| **Settings** | Application settings and account actions; online storage is planned but not implemented |

### Technologies Used

The application also provides a TCP server/client console for exchanging quiz updates across connected instances.
- **C#** and **.NET 8**
- **Windows Forms** for the desktop user interface
- **Microsoft.Data.SqlClient** and **SQL Server** for database access and persistence
- **TCP sockets** (`TcpListener`, `TcpClient`, `NetworkStream`) for network messaging
- **.NET Tasks, async/await, cancellation tokens, and `SemaphoreSlim`** for responsive asynchronous operations and safe concurrent writes
- **CSV** output for exporting results

## Build and Run

### Requirements

- Windows 10 or later
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- SQL Server Express, or another SQL Server instance (see [Database Setup](#database-setup))

### From PowerShell

Run these commands from the repository root:

```powershell
dotnet restore .\QuizApp\QuizApp.csproj
dotnet build .\QuizApp\QuizApp.csproj
dotnet run --project .\QuizApp\QuizApp.csproj
```

Alternatively, open `QuizApp.sln` in Visual Studio, select `QuizApp` as the startup project, and run it.

## Database Setup

The app uses `Microsoft.Data.SqlClient`. By default, it connects to the local SQL Server Express instance using Windows Integrated Authentication:

```text
Data Source=.\SQLEXPRESS;Integrated Security=True;TrustServerCertificate=True;Encrypt=False;
```

The database is named `QuizManagement`. At startup, the app creates the database and required tables if they do not exist. The SQL Server account must have permission to create a database; alternatively, an administrator can provision the database first.

To connect to a different SQL Server, set `QUIZAPP_SQL_CONNECTION_STRING` before launching. The app always selects the `QuizManagement` catalog, overriding any catalog in the supplied value. Example:

```powershell
$env:QUIZAPP_SQL_CONNECTION_STRING = "Data Source=localhost;Integrated Security=True;TrustServerCertificate=True;Encrypt=False;"
dotnet run --project .\QuizApp\QuizApp.csproj
```

## Sample Accounts

The first launch initializes sample data and these accounts:

| Role | Username / email | Password |
|:--|:--|:--|
| Teacher | `teacher@quiz.com` | `Teacher@123` |
| Student | `student` | `Student@123` |

**Security note:** Change the sample passwords before using the application with real users.

## Network Guide

### Start the server

1. Launch the app on the computer that will host the quiz-update server and sign in.
2. Open the **Network** tab, then choose **Open server console**.
3. Keep the default port `5055`, or enter an unused TCP port from `1` to `65535`.
4. Select **Start server** and leave the console running while clients are connected.

The server listens on all local network interfaces (`IPAddress.Any`, or `0.0.0.0`). For connections from other computers, permit inbound TCP traffic on the selected port in Windows Firewall and any network firewall.

### Connect a client

1. Launch the app on each client computer and sign in.
2. Open the **Network** tab and select **Connect as client**.
3. Enter the server computer's IP address or host name, and the same port used by the server.
4. Select **Connect**. Once connected, use the message field to send a quiz update.
5. Select **Disconnect** when finished.

### IP address and port

| Where the client runs | Address to enter |
|:--|:--|
| Same computer as the server | `127.0.0.1` |
| Another computer on the same LAN | Server computer's private IPv4 address, e.g. `192.168.1.25`, or its host name |

The default TCP port is **`5055`** and can be changed in both consoles; the server and client values must match. Find the server's local address with `ipconfig` on that computer. No public IP is provided by the project; remote reachability depends on network and firewall configuration.

## Multithreading

Socket operations use asynchronous .NET tasks and cancellation tokens so they do not block the Windows Forms UI thread. The server has an asynchronous accept loop and handles connected clients concurrently, with a separate asynchronous message-reading task per client. Client connections, sends, and receives are also asynchronous. A `SemaphoreSlim` write gate serializes writes to each network stream to prevent concurrent messages from interleaving. UI updates are dispatched through `Progress<NetworkUpdate>` to the Windows Forms synchronization context.

## Network Features

- Start and stop the TCP server and choose its listening port.
- Connect multiple clients and view connected endpoints and server activity.
- Send one-line quiz updates from a client; the server relays updates to connected clients.
- Broadcast teacher updates from the server.
- UTF-8, newline-delimited messages with a 64 KB maximum size.
- Cancel pending client connections, disconnect clients, and close active connections during server shutdown.

## Limitations

TCP networking exchanges text updates and coordination messages only. It does **not** transfer quiz records, accounts, answers, or results between computers. Each application instance uses the SQL Server database configured for that instance. The Settings screen's **Online (planned)** storage option is not implemented; database storage still requires SQL Server.

---

<div align="center">
  <sub>Quiz Management System · Misr University for Science and Technology</sub>
</div>
