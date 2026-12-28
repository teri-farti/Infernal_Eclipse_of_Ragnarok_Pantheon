using System;

namespace IEoOC.Optimization;

// Stopwatch intervals between complete renders, including stalls. No simulation clock here.
internal sealed class FrameMetrics
{
    private readonly double[] history = new double[2048];
    private readonly double[] sorted = new double[2048];
    private readonly (double At, int A, int B, int C)[] collections = new (double, int, int, int)[128];
    private int index, size, head, length;
    private double elapsed, window;
    private int count;
    internal double Fps { get; private set; }
    internal double Milliseconds { get; private set; }
    internal double Low { get; private set; }
    internal (double Gen0, double Gen1, double Gen2) Gc { get; private set; }

    internal void Reset(int gen0, int gen1, int gen2)
    {
        index = size = head = count = 0;
        elapsed = window = Fps = Milliseconds = Low = 0;
        Gc = default;
        collections[0] = (0, gen0, gen1, gen2);
        length = 1;
    }

    internal bool Add(double ms)
    {
        if (ms <= 0 || !double.IsFinite(ms)) return false;
        history[index] = ms;
        index = (index + 1) % history.Length;
        size = Math.Min(size + 1, history.Length);
        elapsed += ms;
        window += ms;
        count++;
        if (window < 500) return false;
        Milliseconds = window / count;
        Fps = 1000 / Milliseconds;
        window = count = 0;
        Array.Copy(history, sorted, size);
        Array.Sort(sorted, 0, size);
        double slow = 0;
        int worst = (size + 99) / 100;
        for (int i = size - worst; i < size; i++) slow += sorted[i];
        Low = 1000 * worst / slow;
        return true;
    }

    // Half-second samples, normalized over the actual observed time during startup.
    internal void SampleGc(int a, int b, int c)
    {
        while (length > 1 && elapsed - collections[(head + 1) % collections.Length].At >= 60000) {
            head = (head + 1) % collections.Length;
            length--;
        }
        var first = collections[head];
        if (elapsed <= first.At) return;
        double scale = 60000 / (elapsed - first.At);
        Gc = ((a - first.A) * scale, (b - first.B) * scale, (c - first.C) * scale);
        collections[(head + length++) % collections.Length] = (elapsed, a, b, c);
    }
}
