using System;

namespace JLOR.Performance;

// One sample is an approximately 1.5 second window of gameplay.
internal sealed class RenderScalePolicy
{
    private readonly float _minimum;
    private int _slow, _fast;
    private float _probeMs, _beforeProbe, _cooldown;
    internal float Maximum { get; }
    internal float Scale { get; private set; }

    internal RenderScalePolicy(float baseline)
    {
        Scale = Maximum = baseline;
        _minimum = Math.Min(baseline, Math.Max(0.6f, baseline * 0.75f));
    }

    internal float Observe(float frameMs, float gpuMs, float seconds, int hz, int sync, int fpsCap)
    {
        if (Maximum <= _minimum) return Scale;
        int target = hz > 0 ? Math.Min(60, hz / Math.Max(1, sync)) : 60;
        if (sync == 0 && fpsCap > 0) target = Math.Min(target, fpsCap);
        float budget = 1000f / Math.Max(1, target);

        // With no GPU timing, roll back a trial reduction if it did not
        // improve frame time. Avoid repeatedly blurring a CPU-bound scene.
        if (_probeMs > 0)
        {
            bool improved = frameMs < _probeMs * 0.97f;
            _probeMs = 0;
            if (!improved)
            {
                _cooldown = seconds + 20f;
                return Scale = _beforeProbe;
            }
        }

        bool slow = seconds >= _cooldown && frameMs > budget * 1.10f && (gpuMs == 0 || gpuMs > budget * 0.95f);
        _slow = slow ? _slow + 1 : 0;
        _fast = frameMs <= budget * 1.04f && gpuMs < budget * 0.80f ? _fast + 1 : 0;
        if (_slow >= 2 && Scale > _minimum)
        {
            if (gpuMs == 0)
            {
                _probeMs = frameMs;
                _beforeProbe = Scale;
            }
            Scale = Math.Max(_minimum, Scale - 0.1f);
            _slow = 0;
        }
        else if (_fast >= 4 && Scale < Maximum)
        {
            Scale = Math.Min(Maximum, Scale + 0.1f);
            _fast = 0;
        }
        return Scale;
    }
}
