using System;

namespace NaviaGunbrellaCursor;

/// <summary>
/// Damped pendulum + inertia physics for chibi Navia hanging from the gunbrella handle.
/// Positive angle rotates clockwise (bottom swings left); negative swings right.
/// </summary>
public sealed class PhysicsEngine
{
    public float AngleRad { get; private set; }
    public float AngularVel { get; private set; }
    public float BobOffsetY { get; private set; }
    public float RecoilAmount { get; private set; }
    public float GunbrellaAngleOffsetRad { get; private set; }
    public float SpeedNormalized { get; private set; }
    public float AnimFrameAccumulator { get; private set; }
    public int ClickAnimTimerMs { get; private set; }

    private float _prevCursorX;
    private float _prevCursorY;
    private float _prevVelX;
    private float _prevVelY;
    private float _idleTime;
    private float _bobVelY;
    private float _recoilVel;
    private float _gunTiltVel;
    private bool _initialized;

    public void Reset(float cursorX, float cursorY)
    {
        _prevCursorX = cursorX;
        _prevCursorY = cursorY;
        _prevVelX = 0f;
        _prevVelY = 0f;
        AngleRad = 0f;
        AngularVel = 0f;
        BobOffsetY = 0f;
        _bobVelY = 0f;
        RecoilAmount = 0f;
        _recoilVel = 0f;
        GunbrellaAngleOffsetRad = 0f;
        _gunTiltVel = 0f;
        SpeedNormalized = 0f;
        _idleTime = 0f;
        AnimFrameAccumulator = 0f;
        _initialized = true;
    }

    public void TriggerClick()
    {
        // Playful gunbrella kickback along the shaft + lively swing jolt on hanging Navia.
        RecoilAmount = Math.Clamp(RecoilAmount + 0.85f, 0f, 1.4f);
        _recoilVel = 0f;
        _gunTiltVel += 2.4f;
        AngularVel += (_idleTime % 2f > 1f ? 1f : -1f) * 5.2f;
        _bobVelY -= 52f;
        ClickAnimTimerMs = 300;
    }

    public void Update(float cursorX, float cursorY, float dt, SwingFeel feel, int frameCount)
    {
        if (!_initialized)
        {
            Reset(cursorX, cursorY);
            return;
        }

        dt = Math.Clamp(dt, 0.001f, 0.05f);
        _idleTime += dt;
        if (ClickAnimTimerMs > 0)
        {
            ClickAnimTimerMs = Math.Max(0, ClickAnimTimerMs - (int)(dt * 1000f));
        }

        // Snappy velocity & acceleration so fast mouse flicks and sudden stops transfer strong pendulum momentum!
        float rawVx = (cursorX - _prevCursorX) / dt;
        float rawVy = (cursorY - _prevCursorY) / dt;
        rawVx = Math.Clamp(rawVx, -5500f, 5500f);
        rawVy = Math.Clamp(rawVy, -5500f, 5500f);

        float vx = _prevVelX + (rawVx - _prevVelX) * Math.Clamp(dt * 32f, 0f, 1f);
        float vy = _prevVelY + (rawVy - _prevVelY) * Math.Clamp(dt * 32f, 0f, 1f);

        float ax = Math.Clamp((vx - _prevVelX) / dt, -34000f, 34000f);
        float ay = Math.Clamp((vy - _prevVelY) / dt, -34000f, 34000f);

        _prevCursorX = cursorX;
        _prevCursorY = cursorY;
        _prevVelX = vx;
        _prevVelY = vy;

        float speed = MathF.Sqrt(vx * vx + vy * vy);
        float targetSpeedNorm = Math.Clamp(speed / 1000f, 0f, 1.6f);
        SpeedNormalized += (targetSpeedNorm - SpeedNormalized) * Math.Clamp(dt * 9f, 0f, 1f);

        // Juicy spring-pendulum parameters tuned for strong carry-through momentum & playful rebound oscillations!
        (float gravityK, float damping, float accelScale, float velDrag, float maxAngleDeg, float idleSwayAmp) = feel switch
        {
            SwingFeel.Soft => (34f, 2.35f, 0.00200f, 0.0068f, 52f, 0.030f),
            SwingFeel.Wild => (25f, 0.82f, 0.00520f, 0.0165f, 88f, 0.058f),
            _ => (29f, 1.28f, 0.00360f, 0.0118f, 75f, 0.042f)
        };

        // Gentle continuous dangle wobble so she feels alive even when hovering still.
        float idleSway = MathF.Sin(_idleTime * 2.8f) * idleSwayAmp
                         + MathF.Sin(_idleTime * 6.1f) * (idleSwayAmp * 0.25f);

        // Moving right (+ax impulse & +vx wind drag) swings bottom left (+angle clockwise);
        // stopping suddenly creates strong negative ax that whips her forward past vertical from inertia!
        float driveTorque = (ax * accelScale) + (vx * velDrag);

        float sinA = MathF.Sin(AngleRad - idleSway);
        float cosA = MathF.Cos(AngleRad);

        float angularAcc = -gravityK * sinA + driveTorque * cosA - damping * AngularVel;

        // Vertical jerk pumps existing swing momentum and creates a bouncy stretch/drop feel.
        angularAcc += (-ay * 0.00028f) * sinA;
        AngularVel += angularAcc * dt;
        AngularVel = Math.Clamp(AngularVel, -24f, 24f);
        AngleRad += AngularVel * dt;

        float maxRad = maxAngleDeg * (MathF.PI / 180f);
        if (AngleRad > maxRad)
        {
            AngleRad = maxRad;
            if (AngularVel > 0f) AngularVel *= -0.45f;
        }
        else if (AngleRad < -maxRad)
        {
            AngleRad = -maxRad;
            if (AngularVel < 0f) AngularVel *= -0.45f;
        }

        // Bouncy vertical spring drop/lift when moving up/down or clicking.
        float targetBob = Math.Clamp(-vy * 0.0065f, -7f, 10f);
        float bobAcc = (targetBob - BobOffsetY) * 130f - _bobVelY * 11f;
        _bobVelY += bobAcc * dt;
        BobOffsetY = Math.Clamp(BobOffsetY + _bobVelY * dt, -9f, 12f);

        // Gunbrella recoil & tiny tilt recovery after click.
        float recoilAcc = -RecoilAmount * 160f - _recoilVel * 18f;
        _recoilVel += recoilAcc * dt;
        RecoilAmount = Math.Clamp(RecoilAmount + _recoilVel * dt, -0.25f, 1.5f);

        float tiltAcc = -GunbrellaAngleOffsetRad * 190f - _gunTiltVel * 16f;
        _gunTiltVel += tiltAcc * dt;
        GunbrellaAngleOffsetRad = Math.Clamp(GunbrellaAngleOffsetRad + _gunTiltVel * dt, -0.2f, 0.35f);

        // Multi-leg frantic kick speed: lively even at rest, turbo scramble while moving OR swinging on leftover momentum!
        if (frameCount > 0)
        {
            float baseFps = 14f;
            float speedBonus = SpeedNormalized * 16f;
            float swingEnergy = Math.Clamp(MathF.Abs(AngularVel) * 0.24f + MathF.Abs(AngleRad) * 0.65f, 0f, 1.5f);
            float clickBonus = ClickAnimTimerMs > 0 ? 10f : 0f;
            float animFps = Math.Clamp(baseFps + speedBonus + swingEnergy * 13f + clickBonus, 12f, 38f);
            AnimFrameAccumulator = (AnimFrameAccumulator + animFps * dt) % frameCount;
        }
    }

    public void ForcePose(float angleRad, float recoilAmount, float animFrame, float speedNorm)
    {
        AngleRad = angleRad;
        RecoilAmount = recoilAmount;
        AnimFrameAccumulator = animFrame;
        SpeedNormalized = speedNorm;
        BobOffsetY = 0f;
        GunbrellaAngleOffsetRad = recoilAmount * 0.08f;
    }
}
