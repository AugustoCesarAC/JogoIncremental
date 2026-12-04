using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace JogoIncremental.Core
{
    /// <summary>
    /// Fila de gravação assíncrona atômica do save fora da thread principal com coalescência por arquivo,
    /// troca segura <c>.tmp</c> -&gt; <c>.bak</c> (<see cref="WriteAtomic"/>) e <see cref="Flush"/> síncrono para encerramento/transições.
    /// </summary>
    public sealed class SaveWriteQueue
    {
        struct Job
        {
            public string Path;
            public string Text;
            public bool Critical;
        }

        static readonly Encoding Utf8NoBom = new UTF8Encoding(false);

        readonly Action<string, string> _write;
        readonly Action<string> _onError;
        readonly object _lock = new object();
        readonly List<Job> _pending = new List<Job>();
        bool _running;
        bool _blocked;
        int _written;
        int _skipped;

        public SaveWriteQueue(Action<string, string> write = null, Action<string> onError = null)
        {
            _write = write ?? WriteAtomic;
            _onError = onError;
        }

        public int Written => Volatile.Read(ref _written);
        public int Skipped => Volatile.Read(ref _skipped);

        public bool Blocked
        {
            get
            {
                lock (_lock)
                    return _blocked;
            }
        }

        public bool IsIdle
        {
            get
            {
                lock (_lock)
                    return !_running && _pending.Count == 0;
            }
        }

        public bool Enqueue(string path, string text, bool critical = false)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            if (text == null)
                throw new ArgumentNullException(nameof(text));

            lock (_lock)
            {
                if (_blocked)
                {
                    _skipped++;
                    return false;
                }

                int same = _pending.FindIndex(j => string.Equals(j.Path, path, StringComparison.Ordinal));
                if (same >= 0)
                {
                    Job old = _pending[same];
                    _pending[same] = new Job { Path = path, Text = text, Critical = old.Critical || critical };
                    _skipped++;
                }
                else
                {
                    _pending.Add(new Job { Path = path, Text = text, Critical = critical });
                }

                if (!_running)
                {
                    _running = true;
                    Task.Run(Drain);
                }
            }
            return true;
        }

        /// <summary>
        /// Enfileira (se informado) e aguarda sincronamente todas as gravações pendentes terminarem no disco.
        /// </summary>
        public bool Flush(int timeoutMs = -1) => WaitIdle(timeoutMs);

        /// <summary>
        /// Grava imediatamente e aguarda a fila ficar ociosa (salvamento crítico de saída/transição).
        /// </summary>
        public bool FlushSync(string path, string text, int timeoutMs = -1)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            if (text == null)
                throw new ArgumentNullException(nameof(text));

            WaitIdle(timeoutMs);
            try
            {
                _write(path, text);
                Interlocked.Increment(ref _written);
                return true;
            }
            catch (Exception e)
            {
                try
                {
                    _onError?.Invoke($"Falha ao gravar sincronamente {path}: {e.Message}");
                }
                catch
                {
                    // callback de erro nunca derruba o chamador
                }
                return false;
            }
        }

        public bool WaitIdle(int timeoutMs = -1)
        {
            DateTime limit = timeoutMs < 0 ? DateTime.MaxValue : DateTime.UtcNow.AddMilliseconds(timeoutMs);
            lock (_lock)
            {
                while (_running || _pending.Count > 0)
                {
                    if (timeoutMs < 0)
                    {
                        Monitor.Wait(_lock);
                    }
                    else
                    {
                        int left = (int)Math.Ceiling((limit - DateTime.UtcNow).TotalMilliseconds);
                        if (left <= 0)
                            return false;
                        Monitor.Wait(_lock, left);
                    }
                }
                return true;
            }
        }

        public void Reset(int timeoutMs = -1)
        {
            WaitIdle(timeoutMs);
            lock (_lock)
                _blocked = false;
        }

        void Drain()
        {
            while (true)
            {
                Job job;
                lock (_lock)
                {
                    if (_pending.Count == 0 || _blocked)
                    {
                        _skipped += _pending.Count;
                        _pending.Clear();
                        _running = false;
                        Monitor.PulseAll(_lock);
                        return;
                    }
                    job = _pending[0];
                    _pending.RemoveAt(0);
                }

                try
                {
                    _write(job.Path, job.Text);
                    Interlocked.Increment(ref _written);
                }
                catch (Exception e)
                {
                    if (job.Critical)
                    {
                        lock (_lock)
                            _blocked = true;
                    }
                    try
                    {
                        _onError?.Invoke($"Não foi possível gravar {job.Path}: {e.Message}{(job.Critical ? " (fila travada)" : string.Empty)}");
                    }
                    catch
                    {
                        // log nunca derruba o worker
                    }
                }
            }
        }

        public static void WriteAtomic(string path, string text)
        {
            string folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder))
                Directory.CreateDirectory(folder);

            string temp = path + ".tmp";
            File.WriteAllText(temp, text, Utf8NoBom);
            if (File.Exists(path))
                File.Replace(temp, path, path + ".bak");
            else
                File.Move(temp, path);
        }
    }
}
