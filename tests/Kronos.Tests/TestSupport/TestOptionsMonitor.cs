using System;
using System.Collections.Generic;
using Microsoft.Extensions.Options;

namespace Kronos.Tests.TestSupport
{
    /// <summary>
    /// Test helper: απλή υλοποίηση του <see cref="IOptionsMonitor{T}"/> που
    /// επιτρέπει hot-push νέων τιμών και notification σε subscribers. Αντικαθιστά
    /// τον ανάγκη για "legacy" constructor overloads στις production κλάσεις.
    /// </summary>
    public sealed class TestOptionsMonitor<T> : IOptionsMonitor<T>
    {
        private readonly List<Action<T, string?>> _listeners = new();

        public TestOptionsMonitor(T initial) { CurrentValue = initial; }

        public T CurrentValue { get; private set; }

        public T Get(string? name) => CurrentValue;

        public IDisposable OnChange(Action<T, string?> listener)
        {
            _listeners.Add(listener);
            return new NoopDisposable();
        }

        public void Push(T value)
        {
            CurrentValue = value;
            foreach (var l in _listeners) l(value, null);
        }

        private sealed class NoopDisposable : IDisposable { public void Dispose() { } }
    }

    public static class Options
    {
        public static IOptionsMonitor<T> Monitor<T>(T value) => new TestOptionsMonitor<T>(value);
    }
}
