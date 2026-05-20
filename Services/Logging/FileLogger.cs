using System;
using System.IO;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace WinQuick.Services.Logging
{
    public class FileLogger : ILogger, IDisposable
    {
        private readonly string _logDir;
        private readonly Channel<string> _channel;
        private readonly CancellationTokenSource _cts;
        private readonly Task _writeTask;
        private long _currentSize;

        public FileLogger()
        {
            _logDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WinQuick", "logs");
            Directory.CreateDirectory(_logDir);

            _channel = Channel.CreateBounded<string>(new BoundedChannelOptions(1000)
            {
                FullMode = BoundedChannelFullMode.DropOldest
            });
            _cts = new CancellationTokenSource();
            _writeTask = Task.Run(() => ProcessQueue(_cts.Token));
        }

        public void Log(LogLevel level, string message, Exception? ex = null)
        {
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}";
            if (ex != null)
                line += $"\n{ex}";

            _channel.Writer.TryWrite(line);
        }

        public void Debug(string message) => Log(LogLevel.Debug, message);
        public void Info(string message) => Log(LogLevel.Info, message);
        public void Warn(string message) => Log(LogLevel.Warn, message);
        public void Error(string message, Exception? ex = null) => Log(LogLevel.Error, message, ex);

        private async Task ProcessQueue(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var line = await _channel.Reader.ReadAsync(ct);
                    var filePath = GetLogFilePath();

                    if (_currentSize > 5 * 1024 * 1024)
                    {
                        _currentSize = 0;
                        filePath = filePath.Replace(".log", $"_{DateTime.Now:HHmmss}.log");
                    }

                    File.AppendAllText(filePath, line + Environment.NewLine);
                    _currentSize += line.Length;
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch
                {
                    System.Diagnostics.Debug.WriteLine("FileLogger: write failed");
                }
            }
        }

        private string GetLogFilePath()
        {
            CleanOldLogs();
            return Path.Combine(_logDir, $"{DateTime.Now:yyyy-MM-dd}.log");
        }

        private void CleanOldLogs()
        {
            try
            {
                var cutoff = DateTime.Now.AddDays(-7);
                foreach (var file in Directory.GetFiles(_logDir, "*.log"))
                {
                    if (File.GetCreationTime(file) < cutoff)
                        File.Delete(file);
                }
            }
            catch { }
        }

        public void Dispose()
        {
            _cts.Cancel();
            _channel.Writer.Complete();
            try { _writeTask.Wait(2000); } catch { }
            _cts.Dispose();
        }
    }
}
