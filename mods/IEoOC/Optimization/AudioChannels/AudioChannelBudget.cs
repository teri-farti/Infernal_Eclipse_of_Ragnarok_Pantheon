namespace IEoOC.Optimization;

internal sealed class AudioChannelBudget(int limit)
{
    private readonly HashSet<int> playing = new();
    public bool Acquire(int slot) => playing.Count < limit && playing.Add(slot);
    public void Release(int slot) => playing.Remove(slot);
    public void Clear() => playing.Clear();
}
