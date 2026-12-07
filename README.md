<div align="center">
  <h1>Quiz Management System</h1>
  <p><strong>A desktop quiz and assessment platform</strong></p>
  <p>Built with C# · .NET 8 · Windows Forms · SQL Server · TCP networking</p>
</div>

---

## About the Project

Quiz Management System (QuizApp) is a Windows desktop application for creating, taking, and reporting on quizzes. Teachers can manage quizzes, questions, and users, review performance reports, and export results to CSV. Students can select subjects, take available quizzes, and review their results.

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
- [Build and Run](#build-and-run)
- [Database Setup](#database-setup)
- [Sample Accounts](#sample-accounts)
- [Network Guide](#network-guide)
- [Multithreading](#multithreading)
- [Limitations](#limitations)

## Features

| For teachers | For students |
|:--|:--|
| Create and manage quizzes and questions | Choose study subjects |
| Manage student and teacher accounts | Take available quizzes with a timer |
| View quiz and student performance reports | Review quiz results and progress charts |
| Export results to CSV | View completed quiz results |

The application also provides a TCP server/client console for exchanging quiz updates across connected instances.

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
