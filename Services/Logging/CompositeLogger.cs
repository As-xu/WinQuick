using System;
using System.Collections.Generic;

namespace WinQuick.Services.Logging
{
    public class CompositeLogger : ILogger
    {
        private readonly List<ILogger> _sinks;

        public CompositeLogger() { _sinks = new List<ILogger>(); }
        public CompositeLogger(IEnumerable<ILogger> sinks) { _sinks = new List<ILogger>(sinks); }

        public void AddSink(ILogger sink) => _sinks.Add(sink);

        public void Log(LogLevel level, string message, Exception? ex = null)
        {
            foreach (var sink in _sinks)
                sink.Log(level, message, ex);
        }

        public void Debug(string message) => Log(LogLevel.Debug, message);
        public void Info(string message) => Log(LogLevel.Info, message);
        public void Warn(string message) => Log(LogLevel.Warn, message);
        public void Error(string message, Exception? ex = null) => Log(LogLevel.Error, message, ex);
    }
}
