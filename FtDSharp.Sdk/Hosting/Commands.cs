namespace FtDSharp.Hosting;

internal enum LogLevel { Info, Error }

internal readonly record struct LogCommand(int Behaviour, LogLevel Level, string Text);
