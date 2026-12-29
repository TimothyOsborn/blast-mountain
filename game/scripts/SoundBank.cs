using System;
using System.Collections.Generic;
using Godot;
using Redline.Sim;

namespace Redline.Game;

// Synthesised once, with a bounded pool of overlapping voices. No sim-side audio state.
internal sealed class SoundBank
{
    private readonly AudioStreamPlayer[] _voices = new AudioStreamPlayer[8];
    private readonly Dictionary<string, AudioStreamWav> _tones = new();
    private int _next, _fall;

    public void Build(Node parent)
    {
        for (int i = 0; i < _voices.Length; i++)
        {
            var voice = new AudioStreamPlayer { VolumeDb = -11 };
            parent.AddChild(voice);
            _voices[i] = voice;
        }
        Tone("shot", 400, 140, 70);
        Tone("lock", 320, 60, 370);
        Tone("vent", 960, 190, 180);
        Tone("blast", 180, 1240, 230);
        Tone("fall", 1400, 185, 1150);
        Tone("land", 120, 32, 170);
        Tone("walker", 240, 540, 210);
        Tone("flyer", 1120, 690, 220);
        Tone("turret", 710, 1200, 280);
        Tone("ram", 90, 310, 450);
        Tone("hop", 390, 850, 330);
        Tone("drop", 890, 170, 490);
        Tone("pickup", 540, 1080, 170);
    }

    private void Tone(string key, int from, int to, int ms)
    {
        const int rate = 22050;
        var data = new byte[rate * ms / 1000 * 2];
        double phase = 0;
        for (int i = 0; i < data.Length; i += 2)
        {
            double t = (double)i / data.Length;
            phase += Math.Tau * (from + (to - from) * t) / rate;
            double envelope = Math.Min(1, t * 30) * (1 - t);
            short sample = (short)(21000 * envelope * (Math.Sin(phase) + 0.25 * Math.Sin(phase * 3)));
            data[i] = (byte)sample;
            data[i + 1] = (byte)(sample >> 8);
        }
        _tones[key] = new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = rate, Data = data };
    }

    private void Play(string key, float pitch = 1)
    {
        var voice = _voices[_next];
        _next = (_next + 1) % _voices.Length;
        voice.Stream = _tones[key];
        voice.PitchScale = pitch;
        voice.Play();
    }

    public void OnTick(World w)
    {
        var e = w.Events;
        if ((e & SimEvents.Shot) != 0) Play("shot", 1 + (float)w.Arsenal.Heat.Heat / w.Tuning.HeatMax);
        if ((e & SimEvents.Overheat) != 0) Play("lock");
        if ((e & SimEvents.PerfectVent) != 0) Play("blast");
        else if ((e & (SimEvents.Vent | SimEvents.CoolantUsed)) != 0) Play("vent");
        if ((e & (SimEvents.PickupTaken | SimEvents.BossDefeated)) != 0) Play("pickup");
        foreach (var enemy in w.Enemies)
        {
            if (!enemy.Alive || !enemy.Telegraphing || enemy.Room != w.Room) continue;
            switch (enemy)
            {
                case Walker when enemy.Timer == w.Tuning.WalkerTelegraph: Play("walker"); break;
                case Flyer when enemy.Timer == w.Tuning.FlyerTelegraph: Play("flyer"); break;
                case Turret when enemy.Timer == w.Tuning.TurretTelegraph: Play("turret"); break;
                case Boss when (e & SimEvents.BossTelegraph) != 0:
                    Play(enemy.State switch { Boss.RamWindup => "ram", Boss.HopWindup => "hop", _ => "drop" });
                    break;
            }
        }
        if (w.Player.Vy > 0)
        {
            if (++_fall == 36) Play("fall");
        }
        else
        {
            if (_fall >= 12 && w.Player.Grounded) Play("land");
            _fall = 0;
        }
    }
}
