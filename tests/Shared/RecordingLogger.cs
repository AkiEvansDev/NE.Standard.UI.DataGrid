using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.Extensions.Logging;

namespace NE.Test.Standard.UI.Shared;

/// <summary>One entry a <see cref="RecordingLogger"/> was told: its category, level, event, formatted message and named values.</summary>
internal sealed record RecordedLog(string Category, LogLevel Level, EventId EventId, string Message, IReadOnlyList<KeyValuePair<string, object?>> Values);

/// <summary>
/// A logger that keeps everything it is told, every level enabled, for a test to read back; linked into every test project that
/// reads a log. The loggers a <see cref="RecordingLoggerProvider"/> hands out share its one record.
/// </summary>
internal class RecordingLogger : ILogger
{
    private readonly Lock _sync;
    private readonly List<RecordedLog> _entries;
    private readonly string _category;

    public RecordingLogger()
        : this(new Lock(), [], string.Empty)
    {
    }

    /// <summary>A logger of <paramref name="category"/> writing into <paramref name="shared"/>'s record.</summary>
    public RecordingLogger(RecordingLogger shared, string category)
        : this(shared?._sync ?? throw new ArgumentNullException(nameof(shared)), shared._entries, category)
    {
    }

    private RecordingLogger(Lock sync, List<RecordedLog> entries, string category)
    {
        _sync = sync;
        _entries = entries;
        _category = category;
    }

    public IReadOnlyList<RecordedLog> Entries
    {
        get
        {
            lock (_sync)
                return [.. _entries];
        }
    }

    /// <summary>Every message, whatever its level.</summary>
    public IReadOnlyList<string> Lines
        => [.. Entries.Select(static entry => entry.Message)];

    public IReadOnlyList<string> Warnings
        => At(LogLevel.Warning);

    public IReadOnlyList<string> Errors
        => At(LogLevel.Error);

    public IReadOnlyList<string> Debugs
        => At(LogLevel.Debug);

    public IReadOnlyList<string> At(LogLevel level)
        => [.. Entries.Where(entry => entry.Level == level).Select(static entry => entry.Message)];

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
        => null;

    public bool IsEnabled(LogLevel logLevel)
        => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        ArgumentNullException.ThrowIfNull(formatter);

        IReadOnlyList<KeyValuePair<string, object?>> values = state as IReadOnlyList<KeyValuePair<string, object?>> ?? [];
        RecordedLog entry = new(_category, logLevel, eventId, formatter(state, exception), [.. values]);

        lock (_sync)
            _entries.Add(entry);
    }
}

/// <summary>A <see cref="RecordingLogger"/> for a service that asks for a typed logger.</summary>
internal sealed class RecordingLogger<T> : RecordingLogger, ILogger<T>;

/// <summary>Hands every category a logger writing into one record, <see cref="Log"/>.</summary>
internal sealed class RecordingLoggerProvider : ILoggerProvider
{
    public RecordingLogger Log { get; } = new();

    public ILogger CreateLogger(string categoryName)
        => new RecordingLogger(Log, categoryName);

    public void Dispose()
    {
    }
}
