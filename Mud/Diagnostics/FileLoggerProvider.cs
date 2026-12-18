using System.Text;
using Microsoft.Extensions.Logging;

namespace JitRealm.Mud.Diagnostics;

/// <summary>
/// Writes what the driver logs to a file, one line each, so that it can be read after the console
/// is gone. When the file is over its limit it is renamed to .1, over the one before it, and a new
/// one is started.
/// </summary>
public sealed class FileLoggerProvider : ILoggerProvider
{
    private readonly string _path;
    private readonly long _maxBytes;
    private readonly object _lock = new();
    private StreamWriter? _writer;
    private bool _failed;

    public FileLoggerProvider(string path, int maxMegabytes)
    {
        _path = path;
        _maxBytes = maxMegabytes * 1024L * 1024;
    }

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    public void Dispose()
    {
        lock (_lock)
        {
            _writer?.Dispose();
            _writer = null;
            _failed = true;
        }
    }

    private void Write(string line)
    {
        lock (_lock)
        {
            if (_failed)
                return;

            try
            {
                _writer ??= Open();
                _writer.WriteLine(line);
                if (_maxBytes > 0 && _writer.BaseStream.Length > _maxBytes)
                    StartOver();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The log is a help, not a reason to stop the game
                _failed = true;
                Console.Error.WriteLine($"Cannot write the server log {_path}: {ex.Message}");
            }
        }
    }

    // Read by others while it is written, and shared with a tool started beside the server
    private StreamWriter Open()
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var stream = new FileStream(_path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        return new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
    }

    private void StartOver()
    {
        _writer!.Dispose();
        _writer = null;
        try
        {
            File.Move(_path, _path + ".1", overwrite: true);
        }
        catch (IOException)
        {
            // Another process has the file open; go on writing to it
        }
    }

    private sealed class FileLogger(FileLoggerProvider provider, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
                return;

            var level = logLevel switch
            {
                LogLevel.Trace => "trce",
                LogLevel.Debug => "dbug",
                LogLevel.Information => "info",
                LogLevel.Warning => "warn",
                LogLevel.Error => "fail",
                _ => "crit"
            };
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {level} {category}: {formatter(state, exception)}";
            if (exception is not null)
                line += Environment.NewLine + exception;
            provider.Write(line);
        }
    }
}
