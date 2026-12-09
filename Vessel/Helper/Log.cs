// Code from: https://github.com/FosterFramework/Foster/blob/main/Framework/Utility/Log.cs

using System.Text;

namespace Vessel.Helper;

public static class Log
{
    private static readonly Lock _lock = new();
    private static readonly StringBuilder Logs = new ();
    public static string GetHistory()
    {
        using (_lock.EnterScope())
            return Logs.ToString();
    }

    public delegate void LogHandler(string message);

    public static LogHandler? OnInfo;
    public static void Info(string message, bool clean = false)
    {
        if (!clean)
            message = "INFO: " + message;

        WriteLog(message, OnInfo);
    }

    public static LogHandler? OnWarning;
    public static void Warning(string message) =>
        WriteLog("WARNING: " + message, OnWarning);

    public static LogHandler? OnError;
    public static void Error(string message) =>
        WriteLog("ERROR: " + message, OnError);

    private static void WriteLog(string message, LogHandler? handler)
    {
        using (_lock.EnterScope())
        {
            Logs.AppendLine(message);
            Console.WriteLine(message);
        }

        handler?.Invoke(message);
    }

}