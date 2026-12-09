// Code from: https://github.com/FosterFramework/Foster/blob/main/Framework/Utility/Log.cs

using System.Text;

namespace Vessel.Helper;

public static class Log
{
    private static readonly StringBuilder Logs = new ();
    public static string GetHistory() => Logs.ToString();

    public delegate void LogHandler(string message);

    public static LogHandler? OnInfo;
    public static void Info(string message, bool clean = false)
    {
        if (!clean)
            message = "INFO: " + message;

        Logs.AppendLine(message);
        Console.WriteLine(message);

        OnInfo?.Invoke(message);
    }

    public static LogHandler? OnWarning;
    public static void Warning(string message)
    {
        message = "WARNING: " + message;

        Logs.AppendLine(message);
        Console.WriteLine(message);

        OnWarning?.Invoke(message);
    }

    public static LogHandler? OnError;
    public static void Error(string message)
    {
        message = "ERROR: " + message;

        Logs.AppendLine(message);
        Console.WriteLine(message);

        OnError?.Invoke(message);
    }

}