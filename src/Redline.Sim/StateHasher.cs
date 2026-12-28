using System;

namespace Redline.Sim;

/// <summary>FNV-1a over the raw bits of every value. Any single-bit drift in the simulation changes the hash.</summary>
public struct StateHasher
{
    private ulong _h;
    private bool _started;

    public ulong Value => _started ? _h : 14695981039346656037UL;

    public void Add(ulong v)
    {
        if (!_started) { _h = 14695981039346656037UL; _started = true; }
        for (int i = 0; i < 8; i++)
        {
            _h ^= (v >> (i * 8)) & 0xFF;
            _h *= 1099511628211UL;
        }
    }

    public void Add(double v) => Add((ulong)BitConverter.DoubleToInt64Bits(v));
    public void Add(long v) => Add((ulong)v);
    public void Add(int v) => Add((ulong)(uint)v);
    public void Add(bool v) => Add(v ? 1UL : 0UL);
    public void Add(Vec2 v) { Add(v.X); Add(v.Y); }
}
