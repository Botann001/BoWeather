using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace BoWeather.Particles
{
    public class FallingSnowShelf
    {
        public float Left;
        public float Y;
        public float Width;
        public float Vy;
        public float Vx;
        public float[] SnowHeights;
        public float Alpha;
    }

    public class ParticleSystem
    {
        private readonly List<Particle> _particles = new List<Particle>();
        private readonly Random _rand = new Random();
        private EffectType _currentEffect = EffectType.Snow;
        private DensityLevel _density = DensityLevel.Medium;
        private WindLevel _wind = WindLevel.Breeze;
        private WindDirection _windDirection = WindDirection.West; // Default West (blowing left) as in Snowy!
        private bool _enableWindowPhysics = true;
        private int _screenWidth = 1920;
        private int _screenHeight = 1080;
        private float _tick = 0f;
        private int _prevMouseX = -1;
        private int _prevMouseY = -1;
        private readonly SnowballManager _snowballManager = new SnowballManager();
        private readonly ChristmasManager _christmasManager;
        private readonly SnowplowManager _snowplowManager = new SnowplowManager();
        private readonly List<FallingSnowShelf> _fallingSnowShelves = new List<FallingSnowShelf>();

        public event Action SnowplowSummoned;

        public SnowballManager Snowballs { get { return _snowballManager; } }

        // Autumn & Sakura: leaves / petals settling on ground & windows, props, tools
        private readonly LeafManager _leafManager = new LeafManager();
        private readonly SakuraManager _sakuraManager = new SakuraManager();
        public SakuraManager Sakura { get { return _sakuraManager; } }
        private readonly FireflyRenderer _fireflies = new FireflyRenderer();
        private readonly FireflyJarManager _jarManager = new FireflyJarManager();
        public FireflyJarManager FireflyJars { get { return _jarManager; } }
        private int _fireflyRespawnTimer = 0;

        // The desktop cat (every weather)
        private readonly CatManager _catManager = new CatManager();
        public CatManager Cat { get { return _catManager; } }
        private int _nightWatchTimer = 0;

        /// <summary>A character standing still watching: the fireflies near them answer with a flash.</summary>
        private void FirefliesAnswerWatchers()
        {
            if (++_nightWatchTimer < 50) return;
            _nightWatchTimer = 0;
            int groundY = (_taskbarTop > 100 && _taskbarTop < _screenHeight) ? _taskbarTop : _screenHeight;
            foreach (RainCharacter c in _rainManager.Characters)
            {
                if (c.Leaving || c.State == RainCharacter.StateWalk || c.State == RainCharacter.StateHeld || c.State == RainCharacter.StateFalling) continue;
                float hx = c.X, hy = c.Y - 120f;
                int n = 0;
                for (int i = 0; i < _particles.Count && n < 3; i++)
                {
                    Particle p = _particles[i];
                    if (p.Effect != EffectType.Fireflies || p.IsFadingOut || p.Glow > 0.2f) continue;
                    float d = (p.X - hx) * (p.X - hx) + (p.Y - hy) * (p.Y - hy);
                    if (d > 240f * 240f) continue;
                    FireflyRenderer.Answer(p, 5 + _rand.Next(0, 40));
                    n++;
                }
            }
        }

        /// <summary>Takes up to max free fireflies near (x, y) out of the sky (they go into a jar or net).</summary>
        private List<Particle> CatchFireflies(float x, float y, float radius, int max)
        {
            List<Particle> got = new List<Particle>();
            float r2 = radius * radius;
            for (int i = _particles.Count - 1; i >= 0 && got.Count < max; i--)
            {
                Particle p = _particles[i];
                if (p.Effect != EffectType.Fireflies || p.IsFadingOut || p.Alpha < 0.5f) continue;
                float dx = p.X - x, dy = p.Y - y;
                if (dx * dx + dy * dy > r2) continue;
                _particles.RemoveAt(i);
                got.Add(p);
            }
            return got;
        }

        /// <summary>The free firefly nearest (x, y) within rx / ry, or null (a character looking for one to net).</summary>
        private Particle FindFreeFirefly(float x, float y, float rx, float ry)
        {
            Particle best = null;
            float bd = float.MaxValue;
            for (int i = 0; i < _particles.Count; i++)
            {
                Particle p = _particles[i];
                if (p.Effect != EffectType.Fireflies || p.IsFadingOut || p.Alpha < 0.5f) continue;
                float dx = p.X - x, dy = p.Y - y;
                if (Math.Abs(dx) > rx || Math.Abs(dy) > ry) continue;
                float d = dx * dx + dy * dy;
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        /// <summary>Nearest falling autumn leaf within rx / ry of (x, y) for catching or perching on heads.</summary>
        private Particle FindFallingAutumnLeaf(float x, float y, float rx, float ry)
        {
            Particle best = null;
            float bd = float.MaxValue;
            for (int i = 0; i < _particles.Count; i++)
            {
                Particle p = _particles[i];
                if (p.Effect != EffectType.AutumnLeaves || p.IsFadingOut || p.State != ParticleState.Falling || p.Alpha < 0.5f) continue;
                float dx = p.X - x, dy = p.Y - y;
                if (Math.Abs(dx) > rx || Math.Abs(dy) > ry) continue;
                float d = dx * dx + dy * dy;
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        /// <summary>Nearest falling sakura petal within rx / ry of (x, y) for catching or perching on heads.</summary>
        private Particle FindFallingSakuraPetal(float x, float y, float rx, float ry)
        {
            Particle best = null;
            float bd = float.MaxValue;
            for (int i = 0; i < _particles.Count; i++)
            {
                Particle p = _particles[i];
                if (p.Effect != EffectType.Sakura || p.IsFadingOut || p.State != ParticleState.Falling || p.Alpha < 0.5f) continue;
                float dx = p.X - x, dy = p.Y - y;
                if (Math.Abs(dx) > rx || Math.Abs(dy) > ry) continue;
                float d = dx * dx + dy * dy;
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        /// <summary>Nearest falling snowflake (non-dust) within rx / ry of (x, y) for characters catching snow.</summary>
        private Particle FindFallingSnowflake(float x, float y, float rx, float ry)
        {
            Particle best = null;
            float bd = float.MaxValue;
            for (int i = 0; i < _particles.Count; i++)
            {
                Particle p = _particles[i];
                if (p.Effect != EffectType.Snow || p.IsFadingOut || p.State != ParticleState.Falling || p.Alpha < 0.5f || p.Variant == 4) continue;
                float dx = p.X - x, dy = p.Y - y;
                if (Math.Abs(dx) > rx || Math.Abs(dy) > ry) continue;
                float d = dx * dx + dy * dy;
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        /// <summary>Nearest falling sakura petal or autumn leaf within rx / ry of (x, y) for the cat to bat.</summary>
        private Particle FindFallingPetalOrLeaf(float x, float y, float rx, float ry)
        {
            Particle best = null;
            float bd = float.MaxValue;
            for (int i = 0; i < _particles.Count; i++)
            {
                Particle p = _particles[i];
                if ((p.Effect != EffectType.Sakura && p.Effect != EffectType.AutumnLeaves) || p.IsFadingOut || p.State != ParticleState.Falling || p.Alpha < 0.5f) continue;
                float dx = p.X - x, dy = p.Y - y;
                if (Math.Abs(dx) > rx || Math.Abs(dy) > ry) continue;
                float d = dx * dx + dy * dy;
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        /// <summary>A firefly let out of a jar or net flies off from (x, y).</summary>
        private void ReleaseFirefly(float x, float y, int palette, float size, float vx, float vy, bool fading)
        {
            Particle p = CreateParticle(true, EffectType.Fireflies);
            p.X = x; p.Y = y; p.PrevY = y;
            p.Variant = palette;
            p.Depth = 2;
            p.Size = Math.Max(2.1f, size + 0.4f);
            p.Heading = (float)Math.Atan2(vy, vx);
            p.Boost = 2.5f;
            p.SyncGroup = false;
            p.FlashTimer = 10;
            for (int k = 0; k < p.TrailX.Length; k++) { p.TrailX[k] = x; p.TrailY[k] = y; }
            p.Alpha = 1f;
            p.TargetAlpha = 1f;
            p.IsFadingOut = fading;
            _particles.Add(p);
        }

        /// <summary>A firefly let out of a jar by a character: flies up and circles around them for a while, then wanders off.</summary>
        private void ReleaseSwirling(float x, float y, int palette, float size, float turn, int frames)
        {
            ReleaseFirefly(x, y, palette, size, 0f, -1f, false);
            Particle p = _particles[_particles.Count - 1];
            p.Heading = -(float)Math.PI / 2f;
            p.Turn = turn;
            p.SwirlFrames = frames;
            p.Boost = Math.Max(0f, 1.6f / Math.Max(0.2f, p.Speed) - 1f);   // about 1.6 px per frame while circling
        }

        /// <summary>Left click on a free firefly: it flashes and darts off, the ones nearby answer. True if one was hit.</summary>
        public bool StartleFireflyAt(float x, float y)
        {
            Particle hit = null;
            float best = 22f * 22f;
            for (int i = 0; i < _particles.Count; i++)
            {
                Particle p = _particles[i];
                if (p.Effect != EffectType.Fireflies || p.IsFadingOut) continue;
                float d = (p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y);
                if (d < best) { best = d; hit = p; }
            }
            if (hit == null) return false;
            FireflyRenderer.Startle(hit, x, y);
            for (int i = 0; i < _particles.Count; i++)
            {
                Particle p = _particles[i];
                if (p == hit || p.Effect != EffectType.Fireflies || p.IsFadingOut) continue;
                float d = (float)Math.Sqrt((p.X - hit.X) * (p.X - hit.X) + (p.Y - hit.Y) * (p.Y - hit.Y));
                if (d < 200f) FireflyRenderer.Answer(p, 10 + (int)(d * 0.18f) + _rand.Next(0, 12));
            }
            return true;
        }

        /// <summary>Fireflies look best a little sparser than falling weather.</summary>
        private int ParticleCountFor(EffectType effect)
        {
            float scale = (_screenWidth * _screenHeight) / (1920f * 1080f);
            if (scale < 1.0f) scale = 1.0f;
            int count = (int)((int)_density * scale);
            if (effect == EffectType.Fireflies) count = Math.Max(14, (int)(count * 0.55f));
            return count;
        }
        public LeafManager Leaves { get { return _leafManager; } }

        // Rain: puddles, bucket / umbrella / mop, standing buckets, rainbow afterwards
        private readonly RainManager _rainManager = new RainManager();
        public RainManager Rain { get { return _rainManager; } }
        public ChristmasManager Christmas { get { return _christmasManager; } }
        public SnowplowManager Snowplow { get { return _snowplowManager; } }

        public void SummonSnowplow()
        {
            SummonSnowplowLocal();
            if (SnowplowSummoned != null)
            {
                SnowplowSummoned();
            }
        }

        public void SummonSnowplowLocal()
        {
            int groundY = (_taskbarTop > 100 && _taskbarTop < _screenHeight) ? _taskbarTop : _screenHeight;
            _snowplowManager.Summon(_screenWidth, groundY);
        }

        private bool _isMeltingSnow = false;

        public EffectType CurrentEffect
        {
            get { return _currentEffect; }
            set
            {
                if (_currentEffect != value)
                {
                    SwitchEffect(value);
                }
            }
        }

        public void SwitchEffect(EffectType newEffect)
        {
            if (_currentEffect == newEffect) return;

            EffectType oldEffect = _currentEffect;
            _currentEffect = newEffect;

            // 1. Mark existing particles to fade out naturally
            for (int i = 0; i < _particles.Count; i++)
            {
                _particles[i].IsFadingOut = true;
            }

            // 2. If transitioning away from snow, melt snow mounds smoothly over ~1.5s
            if (oldEffect == EffectType.Snow)
            {
                _isMeltingSnow = true;
                _snowballManager.StartMelting();
                _fallingSnowShelves.Clear();
            }
            else if (newEffect == EffectType.Snow)
            {
                _isMeltingSnow = false;
            }

            // Ground leaves and sakura props fade away when leaving their season
            if (oldEffect == EffectType.AutumnLeaves) _leafManager.StartFadingAll();
            if (newEffect == EffectType.AutumnLeaves) _leafManager.StopFadingAll();
            if (oldEffect == EffectType.Sakura) _sakuraManager.StartFadingAll();
            if (newEffect == EffectType.Sakura) _sakuraManager.StopFadingAll();

            // Jars open and the fireflies fly away when the season changes
            if (oldEffect == EffectType.Fireflies) _jarManager.StartFadingAll();
            if (newEffect == EffectType.Fireflies)
            {
                _jarManager.StopFadingAll();
                CharacterSprites.PreloadAsync();
            }
            if (newEffect == EffectType.Rain)
            {
                CharacterSprites.PreloadAsync();   // so the Rain Tools panel opens instantly
            }
            // Characters persist across every season; rain props fade & rainbow shows when leaving Rain
            _rainManager.SetWeather(oldEffect, newEffect);

            // 3. Spawn incoming weather particles scattered across screen with smooth fade-in
            float scale = (_screenWidth * _screenHeight) / (1920f * 1080f);
            if (scale < 1.0f) scale = 1.0f;
            int count = ParticleCountFor(newEffect);

            for (int i = 0; i < count; i++)
            {
                Particle p = CreateParticle(true, newEffect);
                p.Alpha = 0.0f;
                p.TargetAlpha = 1.0f;
                p.IsFadingOut = false;
                _particles.Add(p);
            }
        }

        public DensityLevel Density
        {
            get { return _density; }
            set
            {
                _density = value;
                RebuildParticles();
            }
        }

        public WindLevel Wind
        {
            get { return _wind; }
            set { _wind = value; }
        }

        public WindDirection Direction
        {
            get { return _windDirection; }
            set { _windDirection = value; }
        }

        public bool EnableWindowPhysics
        {
            get { return _enableWindowPhysics; }
            set { _enableWindowPhysics = value; }
        }

        private int _taskbarTop = 0;
        public int TaskbarTop
        {
            get { return _taskbarTop; }
            set { _taskbarTop = value; }
        }

        public ParticleSystem(int screenWidth, int screenHeight, bool enableChristmas = true)
        {
            _screenWidth = screenWidth;
            _screenHeight = screenHeight;
            // Every monitor gets a ChristmasManager so decorations can live on any screen.
            // Only the primary loads the settings file; it hands secondary monitors their items.
            _christmasManager = new ChristmasManager(enableChristmas);
            _jarManager.CatchFromSky = CatchFireflies;
            _jarManager.ReleaseToSky = ReleaseFirefly;
            _rainManager.Jars = _jarManager;
            _rainManager.FindFirefly = FindFreeFirefly;
            _rainManager.Snowballs = _snowballManager;
            _rainManager.Christmas = _christmasManager;
            _rainManager.Snowplow = _snowplowManager;
            _rainManager.FindSnowflake = FindFallingSnowflake;
            _rainManager.Leaves = _leafManager;
            _rainManager.FindAutumnLeaf = FindFallingAutumnLeaf;
            _rainManager.Sakura = _sakuraManager;
            _rainManager.FindSakuraPetal = FindFallingSakuraPetal;
            _rainManager.Cat = _catManager;
            _rainManager.InitWeather(_currentEffect);
            _jarManager.SwirlToSky = ReleaseSwirling;
            _catManager.Jars = _jarManager;
            _catManager.FindFirefly = FindFreeFirefly;
            _catManager.FindFallingPetalOrLeaf = FindFallingPetalOrLeaf;
            _catManager.Rain = _rainManager;
            _catManager.Snowplow = _snowplowManager;
            _catManager.Snowballs = _snowballManager;
            _catManager.Sakura = _sakuraManager;
            RebuildParticles();
        }

        public void SetScreenDimensions(int width, int height)
        {
            _screenWidth = width;
            _screenHeight = height;
            RebuildParticles();
        }

        public void RebuildParticles()
        {
            _particles.Clear();
            int count = ParticleCountFor(_currentEffect);

            for (int i = 0; i < count; i++)
            {
                Particle p = CreateParticle(true);
                _particles.Add(p);
            }
        }

        private Particle CreateParticle(bool randomizeY)
        {
            return CreateParticle(randomizeY, _currentEffect);
        }

        private void InitSnowParticle(Particle p)
        {
            // Snowflake Variants:
            // Variant 0: Bokeh Foreground (10%) - soft radial blur, large, slow drift
            // Variant 1: 6-Arm Dendrite Crystal (20%) - rotating crystalline snowflake with branches
            // Variant 2: 4-Point Diamond / Cross Crystal (15%) - stellar glint crystal
            // Variant 3: Fluffy Midground Flake (30%) - glowing halo + crisp core
            // Variant 4: Distant Snow Dust (25%) - tiny, subtle, slow atmospheric snowfall
            int roll = _rand.Next(0, 100);
            if (roll < 10)
            {
                p.Variant = 0; // Bokeh Foreground
                p.Size = (float)(16.0 + _rand.NextDouble() * 14.0);
                p.BaseVy = (float)(1.5 + _rand.NextDouble() * 1.1);
                p.FlutterSpeed = (float)(0.015 + _rand.NextDouble() * 0.02);
                p.AngularSpeed = (float)((_rand.NextDouble() - 0.5) * 0.8);
                int a = 90 + _rand.Next(0, 50);
                p.Color = Color.FromArgb(a, 220, 240, 255);
            }
            else if (roll < 30)
            {
                p.Variant = 1; // 6-Arm Dendrite Crystal
                p.Size = (float)(8.0 + _rand.NextDouble() * 7.0);
                p.BaseVy = (float)(1.0 + _rand.NextDouble() * 0.9);
                p.FlutterSpeed = (float)(0.025 + _rand.NextDouble() * 0.03);
                p.AngularSpeed = (float)((_rand.NextDouble() - 0.5) * 2.2);
                int a = 190 + _rand.Next(0, 65);
                p.Color = Color.FromArgb(a, 255, 255, 255);
            }
            else if (roll < 45)
            {
                p.Variant = 2; // 4-Point Diamond / Cross Crystal
                p.Size = (float)(5.5 + _rand.NextDouble() * 4.5);
                p.BaseVy = (float)(1.1 + _rand.NextDouble() * 1.0);
                p.FlutterSpeed = (float)(0.025 + _rand.NextDouble() * 0.035);
                p.AngularSpeed = (float)((_rand.NextDouble() - 0.5) * 2.5);
                int a = 190 + _rand.Next(0, 65);
                p.Color = Color.FromArgb(a, 245, 250, 255);
            }
            else if (roll < 75)
            {
                p.Variant = 3; // Fluffy Midground
                p.Size = (float)(3.2 + _rand.NextDouble() * 3.3);
                p.BaseVy = (float)(1.1 + _rand.NextDouble() * 1.2);
                p.FlutterSpeed = (float)(0.02 + _rand.NextDouble() * 0.03);
                p.AngularSpeed = (float)((_rand.NextDouble() - 0.5) * 1.5);
                int a = 180 + _rand.Next(0, 75);
                p.Color = Color.FromArgb(a, 255, 255, 255);
            }
            else
            {
                p.Variant = 4; // Distant Snow Dust
                p.Size = (float)(1.5 + _rand.NextDouble() * 1.8);
                p.BaseVy = (float)(0.6 + _rand.NextDouble() * 0.6);
                p.FlutterSpeed = (float)(0.015 + _rand.NextDouble() * 0.02);
                p.AngularSpeed = 0f;
                int a = 110 + _rand.Next(0, 70);
                p.Color = Color.FromArgb(a, 225, 240, 255);
            }

            p.Vy = p.BaseVy;
            p.Vx = (float)((_rand.NextDouble() - 0.5) * 0.5);
        }

        private Particle CreateParticle(bool randomizeY, EffectType effect)
        {
            Particle p = new Particle();
            p.Effect = effect;
            p.X = (float)(_rand.NextDouble() * (_screenWidth + 60) - 30);
            p.Y = randomizeY ? (float)(_rand.NextDouble() * _screenHeight) : (float)(-_rand.Next(10, 80));
            p.PrevY = p.Y;
            p.FlutterPhase = (float)(_rand.NextDouble() * Math.PI * 2);
            p.FlutterSpeed = (float)(0.02 + _rand.NextDouble() * 0.04);
            p.Angle = (float)(_rand.NextDouble() * 360);
            p.AngularSpeed = (float)((_rand.NextDouble() - 0.5) * 2.5);
            p.MaxRestTime = _rand.Next(200, 500);
            p.RestTimer = 0;
            p.SplashFrame = 0;
            p.Variant = _rand.Next(0, 4);
            p.Alpha = 1.0f;
            p.TargetAlpha = 1.0f;
            p.IsFadingOut = false;

            switch (effect)
            {
                case EffectType.Sakura:
                    p.Size = (float)(10 + _rand.NextDouble() * 10);
                    p.BaseVy = (float)(1.2 + _rand.NextDouble() * 1.5);
                    p.Vy = p.BaseVy;
                    p.Vx = (float)((_rand.NextDouble() - 0.5) * 1.2);
                    int pinkR = 250 + _rand.Next(0, 6);
                    int pinkG = 180 + _rand.Next(0, 30);
                    int pinkB = 200 + _rand.Next(0, 35);
                    p.Color = Color.FromArgb(215, pinkR, pinkG, pinkB);
                    break;

                case EffectType.Snow:
                    InitSnowParticle(p);
                    break;

                case EffectType.AutumnLeaves:
                    p.Size = (float)(14 + _rand.NextDouble() * 12);
                    p.BaseVy = (float)(1.5 + _rand.NextDouble() * 1.8);
                    p.Vy = p.BaseVy;
                    p.Vx = (float)((_rand.NextDouble() - 0.5) * 2.0);
                    int palette = _rand.Next(0, 4);
                    if (palette == 0) p.Color = Color.FromArgb(220, 205, 55, 30);
                    else if (palette == 1) p.Color = Color.FromArgb(220, 235, 120, 25);
                    else if (palette == 2) p.Color = Color.FromArgb(220, 240, 175, 35);
                    else p.Color = Color.FromArgb(220, 180, 70, 35);
                    break;

                case EffectType.Rain:
                    p.Size = (float)(14 + _rand.NextDouble() * 10);
                    p.BaseVy = (float)(18.0 + _rand.NextDouble() * 9.0);
                    p.Vy = p.BaseVy;
                    p.Vx = 0f;
                    int rainAlpha = 140 + _rand.Next(0, 80);
                    p.Color = Color.FromArgb(rainAlpha, 210, 230, 255);
                    break;

                case EffectType.Fireflies:
                    _fireflies.Init(p, _rand, _screenWidth, _screenHeight, randomizeY);
                    break;
            }

            return p;
        }

        public void SpawnSnowPuff(float x, float y, int count)
        {
            if (_particles.Count == 0 || count <= 0) return;
            int n = Math.Min(count, _particles.Count);
            for (int i = 0; i < n; i++)
            {
                Particle p = _particles[i];
                p.X = x + (float)(_rand.NextDouble() - 0.5) * 14f;
                p.Y = y + (float)(_rand.NextDouble() - 0.5) * 14f;
                p.State = ParticleState.Falling;
                double angle = _rand.NextDouble() * Math.PI * 2.0;
                double speed = 2.0 + _rand.NextDouble() * 4.0;
                p.Vx = (float)(Math.Cos(angle) * speed);
                // Shower downwards naturally with gravity (positive Vy):
                p.Vy = (float)(Math.Abs(Math.Sin(angle)) * speed * 0.45 + 1.2 + _rand.NextDouble() * 2.5);
                p.Alpha = 1.0f;
            }
        }

        public void Update(WindowManager winMgr, int mouseX, int mouseY)
        {
            Update(winMgr, mouseX, mouseY, false);
        }

        public void Update(WindowManager winMgr, int mouseX, int mouseY, bool isMouseDown)
        {
            _tick += 0.03f;
            float baseWind = 0f;
            if (_wind == WindLevel.Breeze) baseWind = 1.0f;
            else if (_wind == WindLevel.Windy) baseWind = 2.4f;

            float dirSign = (_windDirection == WindDirection.West) ? -1.0f : 1.0f;
            float directionalWind = dirSign * baseWind;
            float dynamicWind = directionalWind + (float)Math.Sin(_tick * 0.5f) * (baseWind * 0.35f);

            // Handle window shake / fling: snow falls DOWN to taskbar and becomes snow pile!
            if (_enableWindowPhysics && winMgr != null)
            {
                List<WindowInfo> windows = winMgr.ActiveWindows;
                for (int w = 0; w < windows.Count; w++)
                {
                    WindowInfo win = windows[w];
                    if (win.IsFlung)
                    {
                        win.IsFlung = false;
                        ShakeOffWindowSnow(win, winMgr);
                    }
                }
            }

            // Handle departed window snow (from minimized, closed, or closed tabs)
            if (_currentEffect == EffectType.Snow && _enableWindowPhysics && winMgr != null)
            {
                List<DepartedSnowShelf> departed = winMgr.TakeDepartedSnowShelves();
                if (departed != null)
                {
                    for (int d = 0; d < departed.Count; d++)
                    {
                        DepartedSnowShelf dep = departed[d];
                        FallingSnowShelf f = new FallingSnowShelf();
                        f.Left = dep.Left;
                        f.Y = dep.Top;
                        f.Width = dep.Width;
                        f.SnowHeights = dep.SnowHeights;
                        f.Vy = 0f;
                        f.Vx = dep.VelocityX * 0.25f;
                        f.Alpha = 1.0f;
                        _fallingSnowShelves.Add(f);
                    }
                }
            }

            // Update falling snow shelves
            int groundY = (_taskbarTop > 100 && _taskbarTop < _screenHeight) ? _taskbarTop : _screenHeight;
            for (int i = _fallingSnowShelves.Count - 1; i >= 0; i--)
            {
                FallingSnowShelf shelf = _fallingSnowShelves[i];
                shelf.Vy += 0.9f;
                shelf.Y += shelf.Vy;
                shelf.Left += shelf.Vx;
                shelf.Vx *= 0.98f;

                // Trail falling snowflakes as the shelf drops
                if (_particles.Count > 0 && _rand.Next(0, 2) == 0)
                {
                    int pIdx = _rand.Next(0, Math.Min(35, _particles.Count));
                    Particle p = _particles[pIdx];
                    p.X = shelf.Left + (float)_rand.NextDouble() * shelf.Width;
                    p.Y = shelf.Y - (float)_rand.NextDouble() * 4f;
                    p.State = ParticleState.Falling;
                    p.Vy = shelf.Vy * 0.75f + (float)(_rand.NextDouble() * 1.5);
                    p.Vx = shelf.Vx * 0.5f + (float)((_rand.NextDouble() - 0.5) * 1.2);
                    p.Alpha = shelf.Alpha;
                }

                // Check landing on another active floating window below
                if (winMgr != null)
                {
                    List<WindowInfo> windows = winMgr.ActiveWindows;
                    bool landedOnWin = false;
                    for (int w = 0; w < windows.Count; w++)
                    {
                        WindowInfo targetWin = windows[w];
                        Rectangle tr = targetWin.Bounds;
                        if (shelf.Left < tr.Right && (shelf.Left + shelf.Width) > tr.Left)
                        {
                            float ledgeY = tr.Top;
                            if (shelf.Y >= ledgeY - 4f && (shelf.Y - shelf.Vy) <= ledgeY + 14f)
                            {
                                if (targetWin.SnowHeights != null && targetWin.SnowHeights.Length > 1 && shelf.SnowHeights.Length > 1)
                                {
                                    float targetStep = (tr.Width - 6f) / (targetWin.SnowHeights.Length - 1);
                                    float shelfStep = shelf.Width / (shelf.SnowHeights.Length - 1);
                                    for (int p = 0; p < shelf.SnowHeights.Length; p++)
                                    {
                                        float h = shelf.SnowHeights[p];
                                        if (h > 0.5f)
                                        {
                                            float colX = shelf.Left + p * shelfStep;
                                            if (colX >= tr.Left + 3f && colX <= tr.Right - 3f)
                                            {
                                                int tCol = (int)((colX - (tr.Left + 3f)) / targetStep);
                                                if (tCol >= 0 && tCol < targetWin.SnowHeights.Length)
                                                {
                                                    targetWin.SnowHeights[tCol] = Math.Min(targetWin.MaxSnowHeights[tCol], targetWin.SnowHeights[tCol] + h * 0.8f);
                                                }
                                            }
                                        }
                                    }
                                }

                                int puffPoints = Math.Min(8, Math.Max(3, (int)(shelf.Width / 80f)));
                                float puffStep = shelf.Width / puffPoints;
                                for (int k = 0; k < puffPoints; k++)
                                {
                                    SpawnSnowPuff(shelf.Left + k * puffStep, ledgeY, 2);
                                }

                                landedOnWin = true;
                                break;
                            }
                        }
                    }
                    if (landedOnWin)
                    {
                        _fallingSnowShelves.RemoveAt(i);
                        continue;
                    }
                }

                // Check landing on Taskbar / Floor Snow
                if (shelf.Y >= groundY - 3f)
                {
                    // Transfer snow into floor mounds
                    if (winMgr != null && winMgr.FloorSnowPoints != null && winMgr.MaxFloorSnowPoints != null)
                    {
                        float floorStep = (float)_screenWidth / (winMgr.FloorSnowPoints.Length - 1);
                        float shelfStep = shelf.Width / Math.Max(1, shelf.SnowHeights.Length - 1);

                        for (int p = 0; p < shelf.SnowHeights.Length; p++)
                        {
                            float h = shelf.SnowHeights[p];
                            if (h > 0.5f)
                            {
                                float colX = shelf.Left + p * shelfStep;
                                if (colX >= 0 && colX < _screenWidth)
                                {
                                    int floorCol = (int)(colX / floorStep);
                                    if (floorCol >= 0 && floorCol < winMgr.FloorSnowPoints.Length)
                                    {
                                        winMgr.FloorSnowPoints[floorCol] = Math.Min(winMgr.MaxFloorSnowPoints[floorCol] * 1.6f, winMgr.FloorSnowPoints[floorCol] + h * 0.7f);
                                        if (floorCol > 0)
                                            winMgr.FloorSnowPoints[floorCol - 1] = Math.Min(winMgr.MaxFloorSnowPoints[floorCol - 1] * 1.6f, winMgr.FloorSnowPoints[floorCol - 1] + h * 0.4f);
                                        if (floorCol < winMgr.FloorSnowPoints.Length - 1)
                                            winMgr.FloorSnowPoints[floorCol + 1] = Math.Min(winMgr.MaxFloorSnowPoints[floorCol + 1] * 1.6f, winMgr.FloorSnowPoints[floorCol + 1] + h * 0.4f);
                                    }
                                }
                            }
                        }
                    }

                    // Snow puff splash on the floor
                    int puffCount = Math.Min(12, Math.Max(4, (int)(shelf.Width / 60f)));
                    float puffStep = shelf.Width / puffCount;
                    for (int k = 0; k < puffCount; k++)
                    {
                        float px = shelf.Left + k * puffStep + (float)(_rand.NextDouble() * 10 - 5);
                        SpawnSnowPuff(px, groundY - 8f, 3);
                    }

                    _fallingSnowShelves.RemoveAt(i);
                    continue;
                }
            }

            // Snow scooping is exclusively handled during active snowball rolling, keeping resting snow mounds pristine and pillowy
            // UpdateMouseSnowSweep(winMgr, mouseX, mouseY);

            // Update interactive snowball rolling, dragging, stacking, snowmen, and snowplow!
            if (_currentEffect == EffectType.Snow || _isMeltingSnow || _snowballManager.Count > 0 || _snowplowManager.IsActive)
            {
                _snowballManager.Update(winMgr, mouseX, mouseY, isMouseDown, _screenWidth, _screenHeight, groundY, SpawnSnowPuff);
                if (_christmasManager != null)
                {
                    _christmasManager.Update(winMgr, _screenWidth, _screenHeight, groundY, SpawnSnowPuff);
                }
                _snowplowManager.Update(winMgr, _snowballManager, _currentEffect, _enableWindowPhysics, _screenWidth, groundY, SpawnSnowPuff);
            }

            if (_currentEffect == EffectType.AutumnLeaves || _leafManager.HasItems)
            {
                _leafManager.Update(winMgr, mouseX, mouseY, _screenWidth, _screenHeight, groundY, dynamicWind);
            }
            if (_currentEffect == EffectType.Sakura || _sakuraManager.HasItems)
            {
                _sakuraManager.Update(winMgr, mouseX, mouseY, _screenWidth, _screenHeight, groundY, dynamicWind);
            }
            if (_currentEffect == EffectType.Rain || _rainManager.HasItems)
            {
                _rainManager.Update(winMgr, mouseX, mouseY, _screenWidth, _screenHeight, groundY, _currentEffect == EffectType.Rain);
            }
            bool rainActive = _currentEffect == EffectType.Rain;
            _fireflies.BeginFrame(_rand);
            if (_currentEffect == EffectType.Fireflies || _jarManager.HasItems)
            {
                _jarManager.Update(winMgr, mouseX, mouseY, _screenWidth, _screenHeight, groundY);
            }
            if (_currentEffect == EffectType.Fireflies)
            {
                if (_rainManager.Characters.Count > 0) FirefliesAnswerWatchers();
                CharacterSprites.PreloadAsync();
            }
            _catManager.CurrentEffect = _currentEffect;
            _catManager.Update(winMgr, _screenWidth, _screenHeight, groundY, mouseX, mouseY);

            // Fireflies caught in jars are slowly replaced by new ones drifting in from below
            if (_currentEffect == EffectType.Fireflies && ++_fireflyRespawnTimer >= 120)
            {
                _fireflyRespawnTimer = 0;
                int free = 0;
                for (int i = 0; i < _particles.Count; i++) if (_particles[i].Effect == EffectType.Fireflies && !_particles[i].IsFadingOut) free++;
                if (free < ParticleCountFor(EffectType.Fireflies) * 0.7f)
                {
                    Particle np = CreateParticle(false, EffectType.Fireflies);
                    np.Alpha = 0f;
                    np.TargetAlpha = 1f;
                    _particles.Add(np);
                }
            }
            else if (_currentEffect != EffectType.Fireflies)
            {
                // Replace falling weather particles consumed by character catches or head-perching
                int target = ParticleCountFor(_currentEffect);
                int active = 0;
                for (int i = 0; i < _particles.Count; i++)
                {
                    if (_particles[i].Effect == _currentEffect && !_particles[i].IsFadingOut) active++;
                }
                for (int added = 0; active < target && added < 4; added++, active++)
                {
                    _particles.Add(CreateParticle(false, _currentEffect));
                }
            }

            float blowX, blowY;
            int blowFacing;
            bool blowing = _leafManager.TryGetBlowerCone(out blowX, out blowY, out blowFacing);
            float fanX, fanY, fanStr;
            int fanDir;
            bool fanning = _sakuraManager.TryGetFanSwirl(out fanX, out fanY, out fanDir, out fanStr);

            for (int i = _particles.Count - 1; i >= 0; i--)
            {
                Particle p = _particles[i];

                if (p.IsFadingOut)
                {
                    p.Alpha -= 0.022f;
                    if (p.Alpha <= 0f)
                    {
                        _particles.RemoveAt(i);
                        continue;
                    }
                }
                else if (p.Alpha < p.TargetAlpha)
                {
                    p.Alpha = Math.Min(p.TargetAlpha, p.Alpha + 0.035f);
                }

                if (p.State == ParticleState.Splashing)
                {
                    p.SplashFrame++;
                    if (p.SplashFrame > 8)
                    {
                        if (p.IsFadingOut)
                        {
                            _particles.RemoveAt(i);
                            continue;
                        }
                        ResetParticle(p);
                    }
                    continue;
                }

                if (p.State == ParticleState.Resting)
                {
                    p.RestTimer++;

                    Rectangle winBounds;
                    bool hasMoved;
                    if (winMgr != null && _enableWindowPhysics && winMgr.TryGetWindowCurrentBounds(p.RestingWindowHandle, out winBounds, out hasMoved))
                    {
                        if (hasMoved)
                        {
                            p.State = ParticleState.Falling;
                            p.Vx = (float)((_rand.NextDouble() - 0.5) * 3.0);
                            p.Vy = (float)(2.0 + _rand.NextDouble() * 3.0); // drop downwards!
                        }
                        else
                        {
                            p.X = winBounds.Left + p.RestingOffsetX;
                            p.Y = winBounds.Top - p.Size * 0.4f;
                        }
                    }
                    else
                    {
                        p.State = ParticleState.Falling;
                        p.Vx = (float)((_rand.NextDouble() - 0.5) * 2.0);
                        p.Vy = (float)(1.5 + _rand.NextDouble() * 2.0);
                    }

                    if (p.RestTimer > p.MaxRestTime)
                    {
                        if (p.Effect == EffectType.Snow)
                        {
                            p.Alpha -= 0.02f;
                            if (p.Alpha <= 0f)
                            {
                                if (p.IsFadingOut)
                                {
                                    _particles.RemoveAt(i);
                                    continue;
                                }
                                ResetParticle(p);
                            }
                        }
                        else
                        {
                            p.State = ParticleState.Falling;
                            p.Vx = (float)(2.0 + _rand.NextDouble() * 2.5);
                            p.Vy = (float)(0.5 + _rand.NextDouble() * 1.0);
                        }
                    }
                    continue;
                }

                p.PrevY = p.Y;
                p.FlutterPhase += p.FlutterSpeed;
                p.Angle += p.AngularSpeed;

                if (p.Effect == EffectType.Fireflies)
                {
                    if (p.TrailX == null) _fireflies.Init(p, _rand, _screenWidth, _screenHeight, true);
                    _fireflies.Update(p, _rand, _screenWidth, _screenHeight, dynamicWind);
                    continue;
                }

                if (p.Effect == EffectType.Rain)
                {
                    p.X += dynamicWind * 1.8f;
                    p.Y += p.Vy;

                    // Caught by the umbrella or a bucket
                    if (rainActive && !p.IsFadingOut && _rainManager.TryCatchDrop(p.X, p.PrevY, p.Y))
                    {
                        ResetParticle(p);
                        continue;
                    }
                }
                else if (p.Effect == EffectType.Snow)
                {
                    float swayAmount = (p.Variant == 0) ? 1.4f : ((p.Variant == 1 || p.Variant == 2) ? 1.0f : 0.6f);
                    float sway = (float)Math.Sin(p.FlutterPhase) * swayAmount;
                    float windFactor = (p.Variant == 0) ? 1.25f : ((p.Variant == 4) ? 0.75f : 1.0f);
                    p.X += sway + dynamicWind * windFactor;
                    p.Y += p.Vy;
                }
                else
                {
                    float sway = (float)Math.Sin(p.FlutterPhase) * (p.Effect == EffectType.AutumnLeaves ? 2.2f : 0.8f);
                    p.X += sway + dynamicWind;
                    p.Y += p.Vy;

                    // The Sensu fan also swirls petals that are still falling
                    if (fanning && p.Effect == EffectType.Sakura)
                    {
                        float fs = SakuraManager.FanStrengthAt(fanX, fanY, fanDir, p.X, p.Y);
                        if (fs > 0f)
                        {
                            p.X += fanDir * fs * 7.5f * fanStr;
                            p.Y -= fs * 3.0f;
                            p.Angle += fanDir * fs * 14f;
                        }
                    }

                    // The leaf blower also pushes leaves that are still falling
                    if (blowing && p.Effect == EffectType.AutumnLeaves)
                    {
                        float bs = LeafManager.BlowerStrengthAt(blowX, blowY, blowFacing, p.X, p.Y);
                        if (bs > 0f)
                        {
                            p.X += blowFacing * bs * 9f;
                            p.Y -= bs * 2.6f;
                            p.Angle += blowFacing * bs * 12f;
                        }
                    }
                }

                // Window collision on floating windows (top ledge)
                if (_enableWindowPhysics && winMgr != null)
                {
                    IntPtr hitHandle;
                    int winTop;
                    float hitOffsetX;

                    if (winMgr.CheckLedgeCollision(p.X, p.Y, p.PrevY, out hitHandle, out winTop, out hitOffsetX))
                    {
                        if (p.Effect == EffectType.Rain)
                        {
                            p.State = ParticleState.Splashing;
                            p.Y = winTop - 2;
                            p.SplashFrame = 0;
                            continue;
                        }
                        else if (p.Effect == EffectType.Snow)
                        {
                            if (p.IsFadingOut)
                            {
                                _particles.RemoveAt(i);
                                continue;
                            }
                            ResetParticle(p);
                            continue;
                        }
                        else if (p.Effect == EffectType.AutumnLeaves && !p.IsFadingOut && _currentEffect == EffectType.AutumnLeaves)
                        {
                            // Autumn leaves stay on top of the window, where the blower and shovel can reach them
                            _leafManager.AddOnWindow(p.X, winTop, hitHandle, hitOffsetX, p.Size, p.Angle, p.Color);
                            ResetParticle(p);
                            continue;
                        }
                        else if (p.Effect == EffectType.Sakura && !p.IsFadingOut && _currentEffect == EffectType.Sakura)
                        {
                            _sakuraManager.AddOnWindow(p.X, winTop, hitHandle, hitOffsetX, p.Size, p.Angle, p.Color);
                            ResetParticle(p);
                            continue;
                        }
                        else
                        {
                            p.State = ParticleState.Resting;
                            p.RestingWindowHandle = hitHandle;
                            p.RestingOffsetX = hitOffsetX;
                            p.Y = winTop - p.Size * 0.4f;
                            p.RestTimer = 0;
                            p.Alpha = 1.0f;
                            continue;
                        }
                    }
                }

                // Floor snow collision at top edge of taskbar
                float floorLevel = (_taskbarTop > 100 && _taskbarTop < _screenHeight) ? _taskbarTop : (_screenHeight - 14);
                if (p.Y > floorLevel)
                {
                    // Autumn leaves & sakura petals settle gently on the ground
                    if (p.Effect == EffectType.AutumnLeaves && !p.IsFadingOut && _currentEffect == EffectType.AutumnLeaves)
                    {
                        _leafManager.AddLanded(p.X, groundY, p.Size, p.Angle, p.Color);
                    }
                    if (p.Effect == EffectType.Sakura && !p.IsFadingOut && _currentEffect == EffectType.Sakura)
                    {
                        _sakuraManager.AddLanded(p.X, groundY, p.Size, p.Angle, p.Color);
                    }
                    // Rain reaching the taskbar fills the puddles
                    if (p.Effect == EffectType.Rain && rainActive && !p.IsFadingOut)
                    {
                        _rainManager.AddRainAt(p.X);
                    }
                    if (p.Effect == EffectType.Snow && winMgr != null && winMgr.FloorSnowPoints != null)
                    {
                        float rel = p.X / _screenWidth;
                        if (rel >= 0f && rel <= 1f)
                        {
                            int col = (int)(rel * (winMgr.FloorSnowPoints.Length - 1));
                            if (col >= 0 && col < winMgr.FloorSnowPoints.Length)
                            {
                                AddSnowFloor(winMgr, col, 2.2f);
                                if (col > 0) AddSnowFloor(winMgr, col - 1, 1.5f);
                                if (col < winMgr.FloorSnowPoints.Length - 1) AddSnowFloor(winMgr, col + 1, 1.5f);
                                if (col > 1) AddSnowFloor(winMgr, col - 2, 0.8f);
                                if (col < winMgr.FloorSnowPoints.Length - 2) AddSnowFloor(winMgr, col + 2, 0.8f);
                            }
                        }
                    }
                    if (p.IsFadingOut)
                    {
                        _particles.RemoveAt(i);
                        continue;
                    }
                    ResetParticle(p);
                }
                else if (p.X < -50)
                {
                    p.X = _screenWidth + 25;
                    p.Y = (float)(_rand.NextDouble() * _screenHeight * 0.7);
                }
                else if (p.X > _screenWidth + 50)
                {
                    p.X = -25;
                    p.Y = (float)(_rand.NextDouble() * _screenHeight * 0.7);
                }
            }

            // Smoothly melt snow mounds when transitioning away from snow
            if (_isMeltingSnow)
            {
                bool anySnowLeft = false;
                if (winMgr != null)
                {
                    if (winMgr.FloorSnowPoints != null)
                    {
                        for (int p = 0; p < winMgr.FloorSnowPoints.Length; p++)
                        {
                            if (winMgr.FloorSnowPoints[p] > 0.05f)
                            {
                                winMgr.FloorSnowPoints[p] = Math.Max(0f, winMgr.FloorSnowPoints[p] - 0.45f);
                                anySnowLeft = true;
                            }
                            else
                            {
                                winMgr.FloorSnowPoints[p] = 0f;
                            }
                        }
                    }

                    List<WindowInfo> windows = winMgr.ActiveWindows;
                    for (int w = 0; w < windows.Count; w++)
                    {
                        WindowInfo win = windows[w];
                        if (win.SnowHeights != null)
                        {
                            for (int p = 0; p < win.SnowHeights.Length; p++)
                            {
                                if (win.SnowHeights[p] > 0.05f)
                                {
                                    win.SnowHeights[p] = Math.Max(0f, win.SnowHeights[p] - 0.45f);
                                    anySnowLeft = true;
                                }
                                else
                                {
                                    win.SnowHeights[p] = 0f;
                                }
                            }
                        }
                    }
                }

                if (!anySnowLeft && _snowballManager.Count == 0)
                {
                    _isMeltingSnow = false;
                }
            }

            // Soft natural snow settling during snow weather
            // Gradually restores swept areas over ~3-4 seconds
            if (_currentEffect == EffectType.Snow && !_isMeltingSnow && winMgr != null)
            {
                if (winMgr.FloorSnowPoints != null && winMgr.MaxFloorSnowPoints != null)
                {
                    for (int p = 0; p < winMgr.FloorSnowPoints.Length; p++)
                    {
                        if (winMgr.FloorSnowPoints[p] < winMgr.MaxFloorSnowPoints[p])
                        {
                            // Slow natural settling (~20-25s) so snowplow trails remain visibly clean
                            winMgr.FloorSnowPoints[p] = Math.Min(winMgr.MaxFloorSnowPoints[p], winMgr.FloorSnowPoints[p] + 0.012f);
                        }
                    }
                }

                List<WindowInfo> windows = winMgr.ActiveWindows;
                for (int w = 0; w < windows.Count; w++)
                {
                    WindowInfo win = windows[w];
                    if (win.SnowHeights != null && win.MaxSnowHeights != null)
                    {
                        for (int p = 0; p < win.SnowHeights.Length; p++)
                        {
                            if (win.SnowHeights[p] < win.MaxSnowHeights[p])
                            {
                                win.SnowHeights[p] = Math.Min(win.MaxSnowHeights[p], win.SnowHeights[p] + 0.020f);
                            }
                        }
                    }
                }
            }

            _prevMouseX = mouseX;
            _prevMouseY = mouseY;
        }

        private static void AddSnowFloor(WindowManager winMgr, int col, float amount)
        {
            if (winMgr.FloorSnowPoints[col] < winMgr.MaxFloorSnowPoints[col])
            {
                winMgr.FloorSnowPoints[col] = Math.Min(winMgr.MaxFloorSnowPoints[col], winMgr.FloorSnowPoints[col] + amount);
            }
        }

        private void ShakeOffWindowSnow(WindowInfo win, WindowManager winMgr)
        {
            if (_currentEffect != EffectType.Snow || win == null || win.SnowHeights == null) return;

            float maxH = 0f;
            for (int p = 0; p < win.SnowHeights.Length; p++)
            {
                if (win.SnowHeights[p] > maxH) maxH = win.SnowHeights[p];
            }
            if (maxH <= 0.5f) return;

            FallingSnowShelf shelf = new FallingSnowShelf();
            shelf.Left = win.Bounds.Left;
            shelf.Y = win.Bounds.Top + 0.5f;
            shelf.Width = win.Bounds.Width;
            shelf.SnowHeights = (float[])win.SnowHeights.Clone();
            shelf.Vy = (float)(2.0 + _rand.NextDouble() * 1.5);
            shelf.Vx = win.VelocityX * 0.35f;
            shelf.Alpha = 1.0f;
            _fallingSnowShelves.Add(shelf);

            for (int p = 0; p < win.SnowHeights.Length; p++)
            {
                win.SnowHeights[p] = 0f; // snow cleared from shaken window!
            }

            // Cascade falling snowflakes showering down from the window towards the floor!
            if (_particles.Count > 0)
            {
                int cascadeCount = Math.Min(25, _particles.Count / 3);
                for (int i = 0; i < cascadeCount; i++)
                {
                    Particle p = _particles[i];
                    p.X = win.Bounds.Left + 10f + (float)_rand.NextDouble() * Math.Max(20f, win.Bounds.Width - 20f);
                    p.Y = win.Bounds.Top + (float)_rand.NextDouble() * 4f;
                    p.State = ParticleState.Falling;
                    p.Vy = (float)(4.5 + _rand.NextDouble() * 3.5); // fast downward drop!
                    p.Vx = win.VelocityX * 0.25f + (float)((_rand.NextDouble() - 0.5) * 3.0);
                    p.Alpha = 1.0f;
                }
            }
        }

        private void UpdateMouseSnowSweep(WindowManager winMgr, int mouseX, int mouseY)
        {
            if (_currentEffect != EffectType.Snow || winMgr == null) return;
            if (mouseX < 0 || mouseY < 0) return;

            bool mouseMoved = (_prevMouseX >= 0) && (Math.Abs(mouseX - _prevMouseX) > 1 || Math.Abs(mouseY - _prevMouseY) > 1);
            if (!mouseMoved) return;

            float sweepRadius = 26.0f;

            // Sweep on active floating windows (snow is above the window: b.Top - 25 to b.Top + 10)
            List<WindowInfo> windows = winMgr.ActiveWindows;
            for (int w = 0; w < windows.Count; w++)
            {
                WindowInfo win = windows[w];
                if (win.SnowHeights == null) continue;
                Rectangle b = win.Bounds;
                if (mouseX >= b.Left - 15 && mouseX <= b.Right + 15 && mouseY >= b.Top - 25 && mouseY <= b.Top + 10)
                {
                    float snowLeft = b.Left + 3f;
                    float snowWidth = b.Width - 6f;
                    if (snowWidth <= 0f) continue;
                    float step = snowWidth / (win.SnowHeights.Length - 1);

                    for (int p = 0; p < win.SnowHeights.Length; p++)
                    {
                        float colX = snowLeft + p * step;
                        float dist = Math.Abs(mouseX - colX);
                        if (dist < sweepRadius)
                        {
                            float ratio = dist / sweepRadius;
                            // Smooth sine curve: scoops cleanly directly under cursor, leaves edge untouched
                            float factor = (float)Math.Sin(ratio * Math.PI * 0.5);
                            float targetH = win.MaxSnowHeights[p] * factor;
                            if (win.SnowHeights[p] > targetH)
                            {
                                win.SnowHeights[p] = targetH;
                            }
                        }
                    }
                }
            }

            // Sweep on taskbar / floor snow
            float floorLevelSweep = (_taskbarTop > 100 && _taskbarTop < _screenHeight) ? _taskbarTop : _screenHeight;
            if (winMgr.FloorSnowPoints != null && mouseY >= floorLevelSweep - 45)
            {
                float step = (float)_screenWidth / (winMgr.FloorSnowPoints.Length - 1);
                for (int p = 0; p < winMgr.FloorSnowPoints.Length; p++)
                {
                    float colX = p * step;
                    float dist = Math.Abs(mouseX - colX);
                    if (dist < sweepRadius)
                    {
                        float ratio = dist / sweepRadius;
                        float factor = (float)Math.Sin(ratio * Math.PI * 0.5);
                        float targetH = winMgr.MaxFloorSnowPoints[p] * factor;
                        if (winMgr.FloorSnowPoints[p] > targetH)
                        {
                            winMgr.FloorSnowPoints[p] = targetH;
                        }
                    }
                }
            }
        }

        private void ResetParticle(Particle p)
        {
            p.Effect = _currentEffect;
            p.X = (float)(_rand.NextDouble() * (_screenWidth + 60) - 30);
            p.Y = (float)(-_rand.Next(10, 60));
            p.PrevY = p.Y;
            p.State = ParticleState.Falling;
            p.RestTimer = 0;
            p.SplashFrame = 0;
            p.Alpha = 1.0f;
            p.TargetAlpha = 1.0f;
            p.IsFadingOut = false;
            p.MaxRestTime = _rand.Next(200, 500);

            switch (_currentEffect)
            {
                case EffectType.Sakura:
                    p.Size = (float)(10 + _rand.NextDouble() * 10);
                    p.BaseVy = (float)(1.2 + _rand.NextDouble() * 1.5);
                    p.Vy = p.BaseVy;
                    p.Vx = (float)((_rand.NextDouble() - 0.5) * 1.2);
                    int pinkR = 250 + _rand.Next(0, 6);
                    int pinkG = 180 + _rand.Next(0, 30);
                    int pinkB = 200 + _rand.Next(0, 35);
                    p.Color = Color.FromArgb(215, pinkR, pinkG, pinkB);
                    break;

                case EffectType.Snow:
                    InitSnowParticle(p);
                    break;

                case EffectType.AutumnLeaves:
                    p.Size = (float)(14 + _rand.NextDouble() * 12);
                    p.BaseVy = (float)(1.5 + _rand.NextDouble() * 1.8);
                    p.Vy = p.BaseVy;
                    p.Vx = (float)((_rand.NextDouble() - 0.5) * 2.0);
                    int palette = _rand.Next(0, 4);
                    if (palette == 0) p.Color = Color.FromArgb(220, 205, 55, 30);
                    else if (palette == 1) p.Color = Color.FromArgb(220, 235, 120, 25);
                    else if (palette == 2) p.Color = Color.FromArgb(220, 240, 175, 35);
                    else p.Color = Color.FromArgb(220, 180, 70, 35);
                    break;

                case EffectType.Rain:
                    p.Size = (float)(14 + _rand.NextDouble() * 10);
                    p.BaseVy = (float)(18.0 + _rand.NextDouble() * 9.0);
                    p.Vy = p.BaseVy;
                    p.Vx = 0f;
                    int rainAlpha = 140 + _rand.Next(0, 80);
                    p.Color = Color.FromArgb(rainAlpha, 210, 230, 255);
                    break;

                case EffectType.Fireflies:
                    _fireflies.Init(p, _rand, _screenWidth, _screenHeight, false);
                    break;
            }
        }

        public void Draw(Graphics g, WindowManager winMgr)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // 1. Draw Puffy Snow Caps ONLY on Floating Windows, Falling Shelves and Floor
            if ((_currentEffect == EffectType.Snow || _isMeltingSnow || _snowballManager.Count > 0 || _fallingSnowShelves.Count > 0 || _snowplowManager.IsActive) && _enableWindowPhysics && winMgr != null)
            {
                List<WindowInfo> windows = winMgr.ActiveWindows;
                for (int w = 0; w < windows.Count; w++)
                {
                    WindowInfo win = windows[w];
                    if (win.SnowHeights != null)
                    {
                        DrawPuffySnowCap(g, win.Bounds.Left, win.Bounds.Top + 0.5f, win.Bounds.Width, win.SnowHeights, true);
                    }
                }

                // Draw Falling Snow Shelves (tumpukan salju yang ikut jatuh saat window diminimize atau ditutup)
                for (int s = 0; s < _fallingSnowShelves.Count; s++)
                {
                    FallingSnowShelf shelf = _fallingSnowShelves[s];
                    DrawPuffySnowCap(g, shelf.Left, shelf.Y, shelf.Width, shelf.SnowHeights, true, shelf.Alpha);
                }

                // Draw Floor Snow on top of Taskbar
                if (winMgr.FloorSnowPoints != null)
                {
                    int floorY = (_taskbarTop > 100 && _taskbarTop < _screenHeight) ? _taskbarTop : _screenHeight;
                    DrawPuffySnowCap(g, 0, floorY, _screenWidth, winMgr.FloorSnowPoints, false);
                }

                // Draw Yellow Tracked Snowplow right along taskbar snow
                _snowplowManager.Draw(g);

                // Draw Interactive Snowballs and Snowmen!
                _snowballManager.Draw(g);

                // Draw Christmas Accessories (Tree, Gifts, String Lights, Star Lights)
                if (_christmasManager != null)
                {
                    int groundY = (_taskbarTop > 100 && _taskbarTop < _screenHeight) ? _taskbarTop : _screenHeight;
                    _christmasManager.Draw(g, winMgr, _screenWidth, _screenHeight, groundY);
                }
            }

            // 1.5 Autumn ground leaves and leaf piles (behind the falling leaves)
            if (_currentEffect == EffectType.AutumnLeaves || _leafManager.HasItems)
            {
                _leafManager.Draw(g);
            }

            // 1.6 Rainbow, puddles, ripples and standing buckets
            if (_currentEffect == EffectType.Rain || _rainManager.HasRainProps)
            {
                _rainManager.DrawRainProps(g);
            }

            // 1.7 Firefly jars standing on the taskbar / windows
            if (_currentEffect == EffectType.Fireflies || _jarManager.HasItems)
            {
                _jarManager.Draw(g);
            }

            // 1.72 Sakura trees, Hanami mats, lanterns, and resting/swirling petals (behind characters)
            if (_currentEffect == EffectType.Sakura || _sakuraManager.HasItems)
            {
                _sakuraManager.Draw(g);
            }

            // 1.75 Human characters (all seasons)
            if (_rainManager.Characters.Count > 0)
            {
                _rainManager.DrawCharacters(g);
            }

            // 1.8 The desktop cat
            _catManager.Draw(g);

            // 1.82 Foreground petting characters & stroke effects (drawn after cat so petting hand rests on cat's head)
            if (_rainManager.Characters.Count > 0)
            {
                _rainManager.DrawPostCat(g);
            }

            // 2. Draw All Falling Particles across the entire screen
            for (int i = 0; i < _particles.Count; i++)
            {
                Particle p = _particles[i];

                if (p.State == ParticleState.Splashing)
                {
                    DrawRainSplash(g, p);
                    continue;
                }

                switch (p.Effect)
                {
                    case EffectType.Sakura:
                        DrawSakuraPetal(g, p);
                        break;
                    case EffectType.Snow:
                        DrawSnowflake(g, p);
                        break;
                    case EffectType.AutumnLeaves:
                        DrawAutumnLeaf(g, p);
                        break;
                    case EffectType.Rain:
                        DrawRaindrop(g, p);
                        break;
                    case EffectType.Fireflies:
                        _fireflies.Draw(g, p);
                        break;
                }
            }

            // 3. Rake / shovel / blower held at the cursor
            if (_currentEffect == EffectType.AutumnLeaves)
            {
                _leafManager.DrawToolOverlay(g);
            }
            else if (_currentEffect == EffectType.Rain)
            {
                _rainManager.DrawToolOverlay(g);
            }
            else if (_currentEffect == EffectType.Fireflies)
            {
                _jarManager.DrawToolOverlay(g);
            }
            else if (_currentEffect == EffectType.Sakura)
            {
                _sakuraManager.DrawToolOverlay(g);
            }
        }

        private void DrawPuffySnowCap(Graphics g, float left, float top, float width, float[] heights, bool isWindow)
        {
            DrawPuffySnowCap(g, left, top, width, heights, isWindow, 1.0f);
        }

        private void DrawPuffySnowCap(Graphics g, float left, float top, float width, float[] heights, bool isWindow, float alpha)
        {
            if (alpha <= 0.01f) return;
            if (heights == null || heights.Length < 2 || width <= 16f) return;

            int n = heights.Length;
            float snowLeft = isWindow ? (left + 3f) : left;
            float snowWidth = isWindow ? (width - 6f) : width;
            if (snowWidth <= 10f) return;
            float step = snowWidth / (n - 1);

            // 1. Check max height across the snow bank
            float maxH = 0f;
            for (int i = 0; i < n; i++)
            {
                if (heights[i] > maxH) maxH = heights[i];
            }
            if (maxH < 0.5f) return;

            // 2. High-quality 5-point smoothing kernel for a soft, pillowy, natural snow blanket
            float[] smoothH = new float[n];
            for (int i = 0; i < n; i++)
            {
                float p2 = (i > 1) ? heights[i - 2] : heights[i];
                float p1 = (i > 0) ? heights[i - 1] : heights[i];
                float c = heights[i];
                float n1 = (i < n - 1) ? heights[i + 1] : heights[i];
                float n2 = (i < n - 2) ? heights[i + 2] : heights[i];
                smoothH[i] = (p2 * 0.10f + p1 * 0.22f + c * 0.36f + n1 * 0.22f + n2 * 0.10f);
            }

            // 3. Top contour: smooth continuous crest rising UPWARDS above the window ledge
            List<PointF> topPts = new List<PointF>(n);
            for (int i = 0; i < n; i++)
            {
                float x = snowLeft + i * step;
                float h = smoothH[i];

                if (isWindow)
                {
                    // Soft rounded corner fillet at window edges
                    float distEdge = Math.Min(x - snowLeft, (snowLeft + snowWidth) - x);
                    if (distEdge < 20f)
                    {
                        float u = distEdge / 20f;
                        h *= (float)Math.Sin(u * Math.PI * 0.5);
                    }
                }

                if (h < 0.1f) h = 0f;
                topPts.Add(new PointF(x, top - h));
            }

            if (topPts.Count < 2) return;

            // 4. Fill volumetric gradient (Snowy / KoiArt aesthetic)
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddCurve(topPts.ToArray(), 0.32f);

                // Perfectly straight flat bottom resting flush against window or taskbar top ledge
                path.AddLine(snowLeft + snowWidth, top, snowLeft, top);
                path.CloseFigure();

                float capTop = top - Math.Max(12.0f, maxH);
                float capBottom = top + 2.0f;

                int a255 = Math.Max(0, Math.Min(255, (int)(255 * alpha)));
                int a222 = Math.Max(0, Math.Min(255, (int)(222 * alpha)));
                int a248 = Math.Max(0, Math.Min(255, (int)(248 * alpha)));
                int a50 = Math.Max(0, Math.Min(255, (int)(50 * alpha)));
                int a235 = Math.Max(0, Math.Min(255, (int)(235 * alpha)));

                if (capBottom > capTop)
                {
                    using (LinearGradientBrush snowGrad = new LinearGradientBrush(
                        new PointF(0, capTop),
                        new PointF(0, capBottom),
                        Color.FromArgb(a255, 255, 255, 255),
                        Color.FromArgb(a255, a222, a235, a248)))
                    {
                        g.FillPath(snowGrad, path);
                    }
                }
                else
                {
                    using (SolidBrush solid = new SolidBrush(Color.FromArgb(a255, 255, 255, 255)))
                    {
                        g.FillPath(solid, path);
                    }
                }

                // 5. Volumetric lighting lines
                if (isWindow)
                {
                    // Soft subtle bottom baseline along the ledge
                    using (Pen shadowPen = new Pen(Color.FromArgb(a50, 135, 165, 195), 1.0f))
                    {
                        g.DrawLine(shadowPen, snowLeft + 4f, top + 0.5f, snowLeft + snowWidth - 4f, top + 0.5f);
                    }
                }

                // Crystalline crest highlight along top ridge (skip cleared bare floor sections)
                using (Pen crestPen = new Pen(Color.FromArgb(a235, 255, 255, 255), 1.0f))
                {
                    if (isWindow)
                    {
                        g.DrawCurve(crestPen, topPts.ToArray(), 0.32f);
                    }
                    else
                    {
                        for (int i = 0; i < topPts.Count - 1; i++)
                        {
                            if (smoothH[i] > 0.4f || smoothH[i + 1] > 0.4f)
                            {
                                g.DrawLine(crestPen, topPts[i], topPts[i + 1]);
                            }
                        }
                    }
                }
            }
        }

        private void DrawSakuraPetal(Graphics g, Particle p)
        {
            GraphicsState state = g.Save();
            g.TranslateTransform(p.X, p.Y);
            g.RotateTransform(p.Angle);

            float tumble = (p.State == ParticleState.Resting) ? 1.0f : (float)Math.Cos(p.FlutterPhase);
            if (Math.Abs(tumble) < 0.15f) tumble = (tumble < 0 ? -0.15f : 0.15f);
            g.ScaleTransform(tumble, 1.0f);

            int alpha = (int)(p.Color.A * p.Alpha);
            if (alpha < 0) alpha = 0;
            if (alpha > 255) alpha = 255;
            Color drawCol = Color.FromArgb(alpha, p.Color.R, p.Color.G, p.Color.B);

            using (SolidBrush brush = new SolidBrush(drawCol))
            {
                float w = p.Size * 0.7f;
                float h = p.Size;

                using (GraphicsPath path = new GraphicsPath())
                {
                    path.AddBezier(0, h * 0.5f, -w * 0.6f, h * 0.1f, -w * 0.7f, -h * 0.3f, -w * 0.2f, -h * 0.5f);
                    path.AddLine(-w * 0.2f, -h * 0.5f, 0, -h * 0.35f);
                    path.AddLine(0, -h * 0.35f, w * 0.2f, -h * 0.5f);
                    path.AddBezier(w * 0.2f, -h * 0.5f, w * 0.7f, -h * 0.3f, w * 0.6f, h * 0.1f, 0, h * 0.5f);
                    path.CloseFigure();
                    g.FillPath(brush, path);
                }
            }

            g.Restore(state);
        }

        private void DrawSnowflake(Graphics g, Particle p)
        {
            int alpha = (int)(p.Color.A * p.Alpha);
            if (alpha <= 0) return;
            if (alpha > 255) alpha = 255;

            // If resting on ledge, render as soft settled snow puff
            if (p.State == ParticleState.Resting)
            {
                float r = Math.Max(1.5f, p.Size * 0.45f);
                using (SolidBrush restBrush = new SolidBrush(Color.FromArgb(alpha, 245, 250, 255)))
                {
                    g.FillEllipse(restBrush, p.X - r, p.Y - r * 0.6f, r * 2f, r * 1.2f);
                }
                return;
            }

            switch (p.Variant)
            {
                case 0: // Bokeh Foreground (Soft radial blur - ultra-fast 3-tier concentric alpha)
                    {
                        float r = p.Size * 0.5f;
                        int aHalo = (int)(alpha * 0.28f);
                        int aMid = (int)(alpha * 0.52f);
                        int aCore = (int)(alpha * 0.85f);

                        using (SolidBrush bHalo = new SolidBrush(Color.FromArgb(aHalo, 210, 235, 255)))
                        {
                            g.FillEllipse(bHalo, p.X - r, p.Y - r, p.Size, p.Size);
                        }
                        using (SolidBrush bMid = new SolidBrush(Color.FromArgb(aMid, 230, 245, 255)))
                        {
                            float rMid = r * 0.65f;
                            g.FillEllipse(bMid, p.X - rMid, p.Y - rMid, rMid * 2f, rMid * 2f);
                        }
                        using (SolidBrush bCore = new SolidBrush(Color.FromArgb(aCore, 255, 255, 255)))
                        {
                            float rCore = r * 0.35f;
                            g.FillEllipse(bCore, p.X - rCore, p.Y - rCore, rCore * 2f, rCore * 2f);
                        }
                    }
                    break;

                case 1: // 6-Arm Dendrite Crystal Snowflake
                    {
                        GraphicsState state = g.Save();
                        g.TranslateTransform(p.X, p.Y);
                        g.RotateTransform(p.Angle);

                        float r = p.Size * 0.5f;
                        float penWidth = Math.Max(1.0f, p.Size * 0.12f);
                        using (Pen pen = new Pen(Color.FromArgb(alpha, 255, 255, 255), penWidth))
                        {
                            // 3 diameters (6 arms) using direct coordinates without rotation loops
                            float dx = r * 0.866f;
                            float dy = r * 0.5f;
                            g.DrawLine(pen, 0f, -r, 0f, r);
                            g.DrawLine(pen, -dx, -dy, dx, dy);
                            g.DrawLine(pen, -dx, dy, dx, -dy);

                            // Branching dendrite needles
                            if (p.Size >= 8.0f)
                            {
                                float br = r * 0.45f;
                                float brLen = r * 0.35f;
                                g.DrawLine(pen, 0f, -br, -brLen, -br + brLen * 0.5f);
                                g.DrawLine(pen, 0f, -br, brLen, -br + brLen * 0.5f);
                                g.DrawLine(pen, 0f, br, -brLen, br - brLen * 0.5f);
                                g.DrawLine(pen, 0f, br, brLen, br - brLen * 0.5f);
                            }
                        }

                        // Center core
                        float coreR = Math.Max(0.8f, r * 0.28f);
                        using (SolidBrush coreBrush = new SolidBrush(Color.FromArgb(alpha, 255, 255, 255)))
                        {
                            g.FillEllipse(coreBrush, -coreR, -coreR, coreR * 2f, coreR * 2f);
                        }

                        g.Restore(state);
                    }
                    break;

                case 2: // 4-Point Diamond / Cross Stellar Crystal
                    {
                        GraphicsState state = g.Save();
                        g.TranslateTransform(p.X, p.Y);
                        g.RotateTransform(p.Angle);

                        float r = p.Size * 0.5f;
                        float penWidth = Math.Max(1.0f, p.Size * 0.13f);
                        using (Pen pen = new Pen(Color.FromArgb(alpha, 245, 250, 255), penWidth))
                        {
                            // Main cross arms
                            g.DrawLine(pen, 0f, -r, 0f, r);
                            g.DrawLine(pen, -r, 0f, r, 0f);

                            // Shorter diagonal glints
                            float diagR = r * 0.45f;
                            g.DrawLine(pen, -diagR, -diagR, diagR, diagR);
                            g.DrawLine(pen, -diagR, diagR, diagR, -diagR);
                        }

                        // Bright center core
                        float coreR = Math.Max(1.0f, r * 0.35f);
                        using (SolidBrush coreBrush = new SolidBrush(Color.FromArgb(alpha, 255, 255, 255)))
                        {
                            g.FillEllipse(coreBrush, -coreR, -coreR, coreR * 2f, coreR * 2f);
                        }

                        g.Restore(state);
                    }
                    break;

                case 3: // Fluffy Midground Snowflake (halo glow + solid core)
                    {
                        float radius = p.Size * 0.5f;
                        using (SolidBrush glowBrush = new SolidBrush(Color.FromArgb((int)(alpha * 0.30f), 215, 235, 255)))
                        {
                            g.FillEllipse(glowBrush, p.X - radius * 1.4f, p.Y - radius * 1.4f, radius * 2.8f, radius * 2.8f);
                        }
                        using (SolidBrush coreBrush = new SolidBrush(Color.FromArgb(alpha, 255, 255, 255)))
                        {
                            g.FillEllipse(coreBrush, p.X - radius, p.Y - radius, radius * 2f, radius * 2f);
                        }
                    }
                    break;

                case 4: // Distant Snow Dust
                default:
                    {
                        float r = Math.Max(0.8f, p.Size * 0.5f);
                        using (SolidBrush dustBrush = new SolidBrush(Color.FromArgb(alpha, 225, 240, 255)))
                        {
                            g.FillEllipse(dustBrush, p.X - r, p.Y - r, r * 2f, r * 2f);
                        }
                    }
                    break;
            }
        }

        private void DrawAutumnLeaf(Graphics g, Particle p)
        {
            GraphicsState state = g.Save();
            g.TranslateTransform(p.X, p.Y);
            g.RotateTransform(p.Angle);

            float tumble = (p.State == ParticleState.Resting) ? 1.0f : (float)Math.Cos(p.FlutterPhase);
            if (Math.Abs(tumble) < 0.2f) tumble = (tumble < 0 ? -0.2f : 0.2f);
            g.ScaleTransform(tumble, 1.0f);

            int alpha = (int)(p.Color.A * p.Alpha);
            if (alpha < 0) alpha = 0;
            if (alpha > 255) alpha = 255;
            Color drawCol = Color.FromArgb(alpha, p.Color.R, p.Color.G, p.Color.B);

            using (SolidBrush brush = new SolidBrush(drawCol))
            {
                float s = p.Size;
                using (GraphicsPath path = new GraphicsPath())
                {
                    PointF[] points = new PointF[]
                    {
                        new PointF(0, -s * 0.6f),
                        new PointF(s * 0.25f, -s * 0.35f),
                        new PointF(s * 0.6f, -s * 0.4f),
                        new PointF(s * 0.35f, -s * 0.1f),
                        new PointF(s * 0.5f, s * 0.2f),
                        new PointF(s * 0.2f, s * 0.2f),
                        new PointF(0, s * 0.55f),
                        new PointF(-s * 0.2f, s * 0.2f),
                        new PointF(-s * 0.5f, s * 0.2f),
                        new PointF(-s * 0.35f, -s * 0.1f),
                        new PointF(-s * 0.6f, -s * 0.4f),
                        new PointF(-s * 0.25f, -s * 0.35f)
                    };
                    path.AddPolygon(points);
                    g.FillPath(brush, path);
                }
            }

            g.Restore(state);
        }

        private void DrawRaindrop(Graphics g, Particle p)
        {
            float dirSign = (_windDirection == WindDirection.West) ? -1.0f : 1.0f;
            float windAngle = dirSign * (_wind == WindLevel.Windy ? 0.35f : (_wind == WindLevel.Breeze ? 0.18f : 0.04f));
            float len = p.Size;
            float dx = (float)Math.Sin(windAngle) * len;
            float dy = (float)Math.Cos(windAngle) * len;

            using (Pen pen = new Pen(p.Color, 1.5f))
            {
                g.DrawLine(pen, p.X, p.Y, p.X + dx, p.Y + dy);
            }
        }

        private void DrawRainSplash(Graphics g, Particle p)
        {
            float progress = p.SplashFrame / 8.0f;
            float rx = 4.0f + progress * 14.0f;
            float ry = 2.0f + progress * 5.0f;
            int alpha = (int)((1.0f - progress) * 160);
            if (alpha > 0)
            {
                using (Pen pen = new Pen(Color.FromArgb(alpha, 210, 230, 255), 1.2f))
                {
                    g.DrawEllipse(pen, p.X - rx, p.Y - ry, rx * 2f, ry * 2f);
                }
            }
        }

    }
}
