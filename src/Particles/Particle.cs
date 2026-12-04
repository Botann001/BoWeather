using System;
using System.Drawing;

namespace BoWeather.Particles
{
    public enum ParticleState
    {
        Falling,
        Resting,
        Splashing
    }

    public class Particle
    {
        public float X;
        public float Y;
        public float PrevY;
        public float Vx;
        public float Vy;
        public float BaseVy;
        public float Size;
        public float Angle;
        public float AngularSpeed;
        public float FlutterPhase;
        public float FlutterSpeed;
        public Color Color;
        public ParticleState State;
        public IntPtr RestingWindowHandle;
        public float RestingOffsetX;
        public int RestTimer;
        public int MaxRestTime;
        public int SplashFrame;
        public int Variant;
        public float Alpha;
        public EffectType Effect;
        public bool IsFadingOut;
        public float TargetAlpha;

        // Fireflies
        public int Depth;              // 0 = far, 1 = middle, 2 = near
        public float Heading;          // flying direction (radians)
        public float Turn;             // current turn rate
        public float Speed;
        public int FlashTimer, FlashPeriod, FlashLen;
        public bool SyncGroup;         // flashes in step with the others in its group
        public float Glow;             // current brightness 0..1
        public float[] TrailX, TrailY; // recent positions while lit
        public int TrailHead;
        public float Boost;            // extra speed after being startled or released, decays
        public int SwirlFrames;        // let out of a jar by a character: keeps circling (Turn / Boost held) for this many frames

        public Particle()
        {
            State = ParticleState.Falling;
            Alpha = 1.0f;
            TargetAlpha = 1.0f;
            IsFadingOut = false;
        }
    }
}

