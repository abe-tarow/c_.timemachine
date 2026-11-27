using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace TimePilot
{
    public enum GamePhase
    {
        Title,
        StageIntro,
        Playing,
        Warping,
        GameOver
    }

    public struct InputState
    {
        public bool Up;
        public bool Down;
        public bool Left;
        public bool Right;
        public bool Fire;
    }

    public sealed class GameEngine
    {
        public const float LogicalWidth = 960f;
        public const float LogicalHeight = 720f;
        public const float HudTopHeight = 58f;
        public const float HudBottomHeight = 32f;
        public const float PlayCenterX = LogicalWidth * 0.5f;
        public const float PlayCenterY = HudTopHeight + (LogicalHeight - HudTopHeight - HudBottomHeight) * 0.5f;

        private const float WorldWrapMargin = 220f;
        private const float PlayerRadius = 15f;
        private const float PlayerSpeed = 248f;
        private const float PlayerTurnRate = 9.8f;
        private const float BulletSpeed = 760f;
        private const float BulletFireInterval = 0.11f;

        private readonly Random _rng = new Random();
        private readonly SoundEngine _sound;
        private readonly string _highScorePath;

        public GamePhase Phase { get; private set; }
        public bool Paused { get; set; }
        public int Score { get; private set; }
        public int HighScore { get; private set; }
        public int Lives { get; private set; }
        public int LoopCount { get; private set; }
        public int EraIndex { get; private set; }
        public EraConfig CurrentEra { get { return EraConfig.AllEras[EraIndex]; } }
        public int EnemiesDestroyedInEra { get; private set; }
        public int EraQuota { get; private set; }
        public int ParachuteCombo { get; private set; }
        public float PhaseTimer { get; private set; }
        public float GameTime { get; private set; }
        public float ScreenShake { get; private set; }
        public float BossWarningTimer { get; private set; }
        public int NextEraYear { get; private set; }
        public bool NewHighScoreAchieved { get; private set; }

        public PlayerState Player { get; private set; }
        public List<PlayerBullet> PlayerBullets { get; private set; }
        public List<Enemy> Enemies { get; private set; }
        public List<EnemyProjectile> EnemyProjectiles { get; private set; }
        public List<Parachutist> Parachutists { get; private set; }
        public List<BackdropObject> Backdrops { get; private set; }
        public List<Particle> Particles { get; private set; }
        public List<FloatingText> FloatingTexts { get; private set; }

        public Enemy CurrentBoss { get; private set; }
        public bool BossActive { get { return CurrentBoss != null && CurrentBoss.Alive; } }

        private int _nextExtraLifeScore;
        private float _enemySpawnTimer;
        private float _formationSpawnTimer;
        private float _supplySpawnTimer;
        private float _parachuteSpawnTimer;
        private int _nextFormationId;
        private readonly Dictionary<int, int> _formationRemaining = new Dictionary<int, int>();

        public GameEngine(SoundEngine sound)
        {
            _sound = sound;
            _highScorePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "highscore.txt");
            Player = new PlayerState();
            PlayerBullets = new List<PlayerBullet>();
            Enemies = new List<Enemy>();
            EnemyProjectiles = new List<EnemyProjectile>();
            Parachutists = new List<Parachutist>();
            Backdrops = new List<BackdropObject>();
            Particles = new List<Particle>();
            FloatingTexts = new List<FloatingText>();

            LoadHighScore();
            EnterTitle();
        }

        private void LoadHighScore()
        {
            HighScore = 10000;
            try
            {
                if (File.Exists(_highScorePath))
                {
                    string txt = File.ReadAllText(_highScorePath).Trim();
                    int val;
                    if (int.TryParse(txt, out val) && val > HighScore)
                    {
                        HighScore = val;
                    }
                }
            }
            catch
            {
            }
        }

        private void SaveHighScore()
        {
            try
            {
                File.WriteAllText(_highScorePath, HighScore.ToString());
            }
            catch
            {
            }
        }

        public void EnterTitle()
        {
            Phase = GamePhase.Title;
            Paused = false;
            EraIndex = 0;
            LoopCount = 1;
            PhaseTimer = 0f;
            Player = new PlayerState();
            Player.Angle = -(float)(Math.PI * 0.25);
            Player.Speed = 160f;
            ClearCombatEntities();
            PopulateBackdrop(CurrentEra);
            SpawnAttractEnemies();
        }

        public void StartNewGame()
        {
            Score = 0;
            Lives = 3;
            LoopCount = 1;
            EraIndex = 0;
            ParachuteCombo = 0;
            NewHighScoreAchieved = false;
            _nextExtraLifeScore = 10000;
            Paused = false;

            BeginEra(0, true);
        }

        private void BeginEra(int eraIndex, bool playFanfare)
        {
            EraIndex = eraIndex;
            EraQuota = CurrentEra.EnemyQuota + (LoopCount - 1) * 8;
            EnemiesDestroyedInEra = 0;
            CurrentBoss = null;
            BossWarningTimer = 0f;

            Player = new PlayerState();
            Player.Speed = PlayerSpeed;
            Player.InvulnTimer = 2.0f;

            ClearCombatEntities();
            PopulateBackdrop(CurrentEra);

            _enemySpawnTimer = 0.6f;
            _formationSpawnTimer = 7.5f;
            _supplySpawnTimer = 11.0f;
            _parachuteSpawnTimer = 9.0f;

            Phase = GamePhase.StageIntro;
            PhaseTimer = 1.85f;

            if (playFanfare && _sound != null)
            {
                _sound.PlayStageStart();
            }
        }

        private void ClearCombatEntities()
        {
            PlayerBullets.Clear();
            Enemies.Clear();
            EnemyProjectiles.Clear();
            Parachutists.Clear();
            Particles.Clear();
            FloatingTexts.Clear();
            _formationRemaining.Clear();
            CurrentBoss = null;
        }

        private void PopulateBackdrop(EraConfig era)
        {
            Backdrops.Clear();
            int farCount = era.IsSpace ? 52 : 16;
            int midCount = era.IsSpace ? 26 : 12;
            int nearCount = era.IsSpace ? 12 : 7;

            AddBackdropLayer(0, farCount, era.IsSpace ? 2.5f : 65f, era.IsSpace ? 4.5f : 115f);
            AddBackdropLayer(1, midCount, era.IsSpace ? 8f : 90f, era.IsSpace ? 18f : 155f);
            AddBackdropLayer(2, nearCount, era.IsSpace ? 18f : 125f, era.IsSpace ? 34f : 210f);
        }

        private void AddBackdropLayer(int layer, int count, float minSize, float maxSize)
        {
            for (int i = 0; i < count; i++)
            {
                BackdropObject obj = new BackdropObject();
                obj.Layer = layer;
                obj.X = (float)(_rng.NextDouble() * (LogicalWidth + WorldWrapMargin * 2f) - WorldWrapMargin);
                obj.Y = (float)(_rng.NextDouble() * (LogicalHeight + WorldWrapMargin * 2f) - WorldWrapMargin);
                obj.Size = minSize + (float)_rng.NextDouble() * (maxSize - minSize);
                obj.Variant = _rng.Next(0, 4);
                obj.Rotation = (float)(_rng.NextDouble() * Math.PI * 2.0);
                obj.RotSpeed = (float)(_rng.NextDouble() * 1.4 - 0.7);
                Backdrops.Add(obj);
            }
        }

        private void SpawnAttractEnemies()
        {
            for (int i = 0; i < 6; i++)
            {
                Enemy e = new Enemy();
                e.Kind = EnemyKind.Standard;
                e.Era = (EraType)(i % 5);
                e.X = (float)(_rng.NextDouble() * LogicalWidth);
                e.Y = HudTopHeight + (float)(_rng.NextDouble() * (LogicalHeight - HudTopHeight - HudBottomHeight));
                e.Angle = (float)(_rng.NextDouble() * Math.PI * 2.0);
                e.Speed = 140f + (i % 3) * 28f;
                e.Radius = 17f;
                e.Hp = 1;
                e.MaxHp = 1;
                e.Alive = true;
                Enemies.Add(e);
            }
        }

        public void Update(float dt, InputState input)
        {
            if (dt > 0.05f) dt = 0.05f;
            if (Paused && Phase == GamePhase.Playing) return;

            GameTime += dt;
            if (ScreenShake > 0f)
            {
                ScreenShake = Math.Max(0f, ScreenShake - dt * 28f);
            }
            if (BossWarningTimer > 0f)
            {
                BossWarningTimer = Math.Max(0f, BossWarningTimer - dt);
            }

            if (Phase == GamePhase.Title)
            {
                UpdateTitleAttract(dt);
                return;
            }

            if (Phase == GamePhase.StageIntro)
            {
                PhaseTimer -= dt;
                ScrollBackdrop(dt, 0.75f);
                UpdateParticles(dt, 0f, 0f);
                Player.ThrustAnim += dt * 16f;
                if (PhaseTimer <= 0f)
                {
                    Phase = GamePhase.Playing;
                }
                return;
            }

            if (Phase == GamePhase.Warping)
            {
                PhaseTimer -= dt;
                Player.ThrustAnim += dt * 28f;
                ScrollBackdrop(dt, 2.8f);
                UpdateParticles(dt, 0f, 0f);
                UpdateFloatingTexts(dt, 0f, 0f);
                if (PhaseTimer <= 0f)
                {
                    int nextEra = EraIndex + 1;
                    if (nextEra >= EraConfig.AllEras.Length)
                    {
                        nextEra = 0;
                        LoopCount++;
                    }
                    BeginEra(nextEra, true);
                }
                return;
            }

            if (Phase == GamePhase.GameOver)
            {
                PhaseTimer += dt;
                ScrollBackdrop(dt, 0.25f);
                UpdateParticles(dt, 0f, 0f);
                UpdateFloatingTexts(dt, 0f, 0f);
                return;
            }

            // Phase == GamePhase.Playing
            UpdatePlayer(dt, input);

            float worldShiftX = 0f;
            float worldShiftY = 0f;
            if (Player.IsAlive)
            {
                worldShiftX = -(float)Math.Cos(Player.Angle) * Player.Speed * dt;
                worldShiftY = -(float)Math.Sin(Player.Angle) * Player.Speed * dt;
            }

            ScrollBackdropByShift(dt, worldShiftX, worldShiftY);
            UpdateSpawners(dt);
            UpdatePlayerBullets(dt, worldShiftX, worldShiftY);
            UpdateEnemies(dt, worldShiftX, worldShiftY);
            UpdateEnemyProjectiles(dt, worldShiftX, worldShiftY);
            UpdateParachutists(dt, worldShiftX, worldShiftY);
            CheckCollisions();
            UpdateParticles(dt, worldShiftX, worldShiftY);
            UpdateFloatingTexts(dt, worldShiftX, worldShiftY);
        }

        private void UpdateTitleAttract(float dt)
        {
            PhaseTimer += dt;
            Player.Angle += dt * 0.28f;
            Player.ThrustAnim += dt * 15f;

            float sx = -(float)Math.Cos(Player.Angle) * 145f * dt;
            float sy = -(float)Math.Sin(Player.Angle) * 145f * dt;
            ScrollBackdropByShift(dt, sx, sy);

            for (int i = 0; i < Enemies.Count; i++)
            {
                Enemy e = Enemies[i];
                e.AnimPhase += dt * 10f;
                e.Angle += (float)Math.Sin(GameTime * 0.8 + i) * dt * 0.7f;
                e.X += ((float)Math.Cos(e.Angle) * e.Speed) * dt + sx;
                e.Y += ((float)Math.Sin(e.Angle) * e.Speed) * dt + sy;
                WrapCoordinate(ref e.X, ref e.Y, 90f);
            }
        }

        private void UpdatePlayer(float dt, InputState input)
        {
            Player.ThrustAnim += dt * 20f;

            if (!Player.IsAlive)
            {
                Player.RespawnTimer -= dt;
                if (Player.RespawnTimer <= 0f)
                {
                    if (Lives > 0)
                    {
                        Player.IsAlive = true;
                        Player.InvulnTimer = 2.6f;
                        Player.FireCooldown = 0.1f;
                        EnemyProjectiles.Clear();
                        // Push nearby enemies safely back from center on respawn
                        for (int i = 0; i < Enemies.Count; i++)
                        {
                            Enemy e = Enemies[i];
                            float dx = e.X - PlayCenterX;
                            float dy = e.Y - PlayCenterY;
                            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
                            if (dist < 170f)
                            {
                                float ang = dist > 1f ? (float)Math.Atan2(dy, dx) : (float)(_rng.NextDouble() * Math.PI * 2.0);
                                e.X = PlayCenterX + (float)Math.Cos(ang) * 210f;
                                e.Y = PlayCenterY + (float)Math.Sin(ang) * 210f;
                            }
                        }
                    }
                    else
                    {
                        Phase = GamePhase.GameOver;
                        PhaseTimer = 0f;
                        if (_sound != null) _sound.PlayGameOver();
                    }
                }
                return;
            }

            if (Player.InvulnTimer > 0f)
            {
                Player.InvulnTimer = Math.Max(0f, Player.InvulnTimer - dt);
            }

            float ix = (input.Right ? 1f : 0f) - (input.Left ? 1f : 0f);
            float iy = (input.Down ? 1f : 0f) - (input.Up ? 1f : 0f);
            if (ix != 0f || iy != 0f)
            {
                Player.TargetAngle = (float)Math.Atan2(iy, ix);
                Player.Angle = RotateToward(Player.Angle, Player.TargetAngle, PlayerTurnRate * dt);
            }

            if (Player.FireCooldown > 0f)
            {
                Player.FireCooldown -= dt;
            }

            if (input.Fire && Player.FireCooldown <= 0f && PlayerBullets.Count < 10)
            {
                Player.FireCooldown = BulletFireInterval;
                PlayerBullet b = new PlayerBullet();
                float cos = (float)Math.Cos(Player.Angle);
                float sin = (float)Math.Sin(Player.Angle);
                b.X = PlayCenterX + cos * 20f;
                b.Y = PlayCenterY + sin * 20f;
                b.Vx = cos * BulletSpeed;
                b.Vy = sin * BulletSpeed;
                b.Angle = Player.Angle;
                b.Life = 0.85f;
                PlayerBullets.Add(b);
                if (_sound != null) _sound.PlayShoot();
            }
        }

        private void ScrollBackdrop(float dt, float speedMult)
        {
            float sx = -(float)Math.Cos(Player.Angle) * Player.Speed * speedMult * dt;
            float sy = -(float)Math.Sin(Player.Angle) * Player.Speed * speedMult * dt;
            ScrollBackdropByShift(dt, sx, sy);
        }

        private void ScrollBackdropByShift(float dt, float shiftX, float shiftY)
        {
            for (int i = 0; i < Backdrops.Count; i++)
            {
                BackdropObject obj = Backdrops[i];
                float parallax = obj.Layer == 0 ? 0.28f : (obj.Layer == 1 ? 0.60f : 1.05f);
                obj.X += shiftX * parallax;
                obj.Y += shiftY * parallax;
                obj.Rotation += obj.RotSpeed * dt;
                WrapCoordinate(ref obj.X, ref obj.Y, WorldWrapMargin);
            }
        }

        private void WrapCoordinate(ref float x, ref float y, float margin)
        {
            float minX = -margin;
            float maxX = LogicalWidth + margin;
            float minY = -margin;
            float maxY = LogicalHeight + margin;

            if (x < minX) x += (maxX - minX);
            else if (x > maxX) x -= (maxX - minX);

            if (y < minY) y += (maxY - minY);
            else if (y > maxY) y -= (maxY - minY);
        }

        private void UpdateSpawners(float dt)
        {
            if (!Player.IsAlive) return;

            // Boss spawn check
            if (!BossActive && EnemiesDestroyedInEra >= EraQuota)
            {
                SpawnBoss();
            }

            // Standard enemy spawner
            int maxRegularEnemies = Math.Min(13, 7 + EraIndex + (LoopCount - 1) * 2);
            if (BossActive) maxRegularEnemies = Math.Max(4, maxRegularEnemies - 3);

            _enemySpawnTimer -= dt;
            if (_enemySpawnTimer <= 0f)
            {
                int activeRegular = CountRegularEnemies();
                if (activeRegular < maxRegularEnemies)
                {
                    SpawnStandardEnemy();
                }
                float baseInterval = Math.Max(0.42f, 1.05f - EraIndex * 0.09f - (LoopCount - 1) * 0.12f);
                _enemySpawnTimer = baseInterval * (0.75f + (float)_rng.NextDouble() * 0.5f);
            }

            // Formation squadron spawner
            if (!BossActive)
            {
                _formationSpawnTimer -= dt;
                if (_formationSpawnTimer <= 0f)
                {
                    SpawnFormationSquadron();
                    _formationSpawnTimer = 11.5f + (float)_rng.NextDouble() * 4.5f;
                }
            }

            // Supply plane spawner (1940 & 1970)
            if (CurrentEra.HasSupplyPlane && !BossActive)
            {
                _supplySpawnTimer -= dt;
                if (_supplySpawnTimer <= 0f)
                {
                    SpawnSupplyPlane();
                    _supplySpawnTimer = 16f + (float)_rng.NextDouble() * 6f;
                }
            }

            // Parachutist spawner
            _parachuteSpawnTimer -= dt;
            if (_parachuteSpawnTimer <= 0f && Parachutists.Count < 1)
            {
                SpawnParachutist();
                _parachuteSpawnTimer = 10.5f + (float)_rng.NextDouble() * 5.0f;
            }
        }

        private int CountRegularEnemies()
        {
            int count = 0;
            for (int i = 0; i < Enemies.Count; i++)
            {
                if (Enemies[i].Alive && Enemies[i].Kind != EnemyKind.Boss)
                {
                    count++;
                }
            }
            return count;
        }

        private void SpawnStandardEnemy()
        {
            // Bias spawn slightly ahead of the player's nose for natural dogfights
            float biasAngle = Player.Angle + (float)(_rng.NextDouble() * Math.PI * 1.4 - Math.PI * 0.7);
            float dist = 540f + (float)_rng.NextDouble() * 110f;

            Enemy e = new Enemy();
            e.Kind = EnemyKind.Standard;
            e.Era = CurrentEra.Type;
            e.X = PlayCenterX + (float)Math.Cos(biasAngle) * dist;
            e.Y = PlayCenterY + (float)Math.Sin(biasAngle) * dist;
            e.Angle = (float)Math.Atan2(PlayCenterY - e.Y, PlayCenterX - e.X) + (float)(_rng.NextDouble() * 0.6 - 0.3);
            e.Speed = CurrentEra.EnemySpeed * (1f + (LoopCount - 1) * 0.14f) * (0.92f + (float)_rng.NextDouble() * 0.18f);
            e.Radius = 17f;
            e.Hp = 1;
            e.MaxHp = 1;
            e.FireTimer = CurrentEra.EnemyFireCooldown * (0.5f + (float)_rng.NextDouble() * 0.8f);
            e.AiTimer = 1.2f + (float)_rng.NextDouble() * 1.8f;
            e.Alive = true;
            Enemies.Add(e);
        }

        private void SpawnFormationSquadron()
        {
            _nextFormationId++;
            int groupId = _nextFormationId;
            int count = 5;
            _formationRemaining[groupId] = count;

            float entryAngle = Player.Angle + (float)(_rng.NextDouble() * 1.2 - 0.6);
            float startDist = 560f;
            float baseX = PlayCenterX + (float)Math.Cos(entryAngle) * startDist;
            float baseY = PlayCenterY + (float)Math.Sin(entryAngle) * startDist;
            float flyAngle = (float)Math.Atan2(PlayCenterY - baseY, PlayCenterX - baseX);
            float perpX = -(float)Math.Sin(flyAngle);
            float perpY = (float)Math.Cos(flyAngle);
            float backX = -(float)Math.Cos(flyAngle);
            float backY = -(float)Math.Sin(flyAngle);

            float speed = CurrentEra.EnemySpeed * (1.08f + (LoopCount - 1) * 0.12f);

            for (int i = 0; i < count; i++)
            {
                int slot = i - 2; // -2, -1, 0, +1, +2 V-shape
                float lateral = slot * 34f;
                float trail = Math.Abs(slot) * 28f;

                Enemy e = new Enemy();
                e.Kind = EnemyKind.Formation;
                e.Era = CurrentEra.Type;
                e.X = baseX + perpX * lateral + backX * trail;
                e.Y = baseY + perpY * lateral + backY * trail;
                e.Angle = flyAngle;
                e.Speed = speed;
                e.Radius = 17f;
                e.Hp = 1;
                e.MaxHp = 1;
                e.FormationGroupId = groupId;
                e.FireTimer = 1.4f + i * 0.25f;
                e.AiTimer = 2.6f;
                e.Alive = true;
                Enemies.Add(e);
            }
        }

        private void SpawnSupplyPlane()
        {
            bool fromLeft = _rng.Next(2) == 0;
            Enemy e = new Enemy();
            e.Kind = EnemyKind.SupplyPlane;
            e.Era = CurrentEra.Type;
            e.X = fromLeft ? -80f : LogicalWidth + 80f;
            e.Y = HudTopHeight + 90f + (float)_rng.NextDouble() * (LogicalHeight - HudTopHeight - HudBottomHeight - 180f);
            e.Angle = fromLeft ? 0f : (float)Math.PI;
            e.Speed = 138f;
            e.Radius = 24f;
            e.Hp = 3;
            e.MaxHp = 3;
            e.FireTimer = 99f;
            e.Alive = true;
            Enemies.Add(e);
        }

        private void SpawnParachutist()
        {
            float spawnAngle = Player.Angle + (float)(_rng.NextDouble() * 1.6 - 0.8);
            float dist = 360f + (float)_rng.NextDouble() * 120f;
            Parachutist p = new Parachutist();
            p.X = PlayCenterX + (float)Math.Cos(spawnAngle) * dist;
            p.Y = PlayCenterY + (float)Math.Sin(spawnAngle) * dist;
            p.SwayPhase = (float)(_rng.NextDouble() * Math.PI * 2.0);
            p.Life = 16f;
            p.Alive = true;
            Parachutists.Add(p);
        }

        private void SpawnBoss()
        {
            float angle = Player.Angle;
            float dist = 540f;
            Enemy boss = new Enemy();
            boss.Kind = EnemyKind.Boss;
            boss.Era = CurrentEra.Type;
            boss.X = PlayCenterX + (float)Math.Cos(angle) * dist;
            boss.Y = PlayCenterY + (float)Math.Sin(angle) * dist;
            boss.Angle = (float)Math.Atan2(PlayCenterY - boss.Y, PlayCenterX - boss.X);
            boss.Speed = CurrentEra.BossSpeed * (1f + (LoopCount - 1) * 0.12f);
            boss.Radius = 40f;
            boss.MaxHp = CurrentEra.BossMaxHp + (LoopCount - 1) * 4;
            boss.Hp = boss.MaxHp;
            boss.FireTimer = 1.4f;
            boss.AiTimer = 0f;
            boss.Alive = true;

            CurrentBoss = boss;
            Enemies.Add(boss);
            BossWarningTimer = 2.6f;

            if (_sound != null) _sound.PlayBossWarning();
        }

        private void UpdatePlayerBullets(float dt, float worldShiftX, float worldShiftY)
        {
            for (int i = PlayerBullets.Count - 1; i >= 0; i--)
            {
                PlayerBullet b = PlayerBullets[i];
                b.X += b.Vx * dt + worldShiftX * 0.35f;
                b.Y += b.Vy * dt + worldShiftY * 0.35f;
                b.Life -= dt;
                if (b.Life <= 0f || b.X < -60f || b.X > LogicalWidth + 60f || b.Y < -60f || b.Y > LogicalHeight + 60f)
                {
                    PlayerBullets.RemoveAt(i);
                }
            }
        }

        private void UpdateEnemies(float dt, float worldShiftX, float worldShiftY)
        {
            float loopRateMult = 1f / (1f + (LoopCount - 1) * 0.18f);

            for (int i = Enemies.Count - 1; i >= 0; i--)
            {
                Enemy e = Enemies[i];
                if (!e.Alive)
                {
                    Enemies.RemoveAt(i);
                    continue;
                }

                e.AnimPhase += dt * 16f;
                if (e.HitFlash > 0f) e.HitFlash = Math.Max(0f, e.HitFlash - dt);

                float dxToPlayer = PlayCenterX - e.X;
                float dyToPlayer = PlayCenterY - e.Y;
                float distToPlayer = (float)Math.Sqrt(dxToPlayer * dxToPlayer + dyToPlayer * dyToPlayer);
                float angleToPlayer = (float)Math.Atan2(dyToPlayer, dxToPlayer);

                if (e.Kind == EnemyKind.Boss)
                {
                    e.AiTimer += dt;
                    // Boss orbits at medium combat distance so it stays engaging and reachable
                    float desiredAngle = angleToPlayer;
                    if (distToPlayer < 230f)
                    {
                        desiredAngle = angleToPlayer + 1.25f;
                    }
                    else if (distToPlayer < 360f)
                    {
                        desiredAngle = angleToPlayer + (float)Math.Sin(e.AiTimer * 0.9f) * 0.85f;
                    }
                    e.Angle = RotateToward(e.Angle, desiredAngle, 1.85f * dt);

                    // Gently pull boss back if player flies very far away
                    float pullBoost = distToPlayer > 560f ? 1.75f : 1.0f;
                    e.X += (float)Math.Cos(e.Angle) * e.Speed * pullBoost * dt + worldShiftX;
                    e.Y += (float)Math.Sin(e.Angle) * e.Speed * pullBoost * dt + worldShiftY;

                    e.FireTimer -= dt;
                    if (e.FireTimer <= 0f && Player.IsAlive && distToPlayer < 520f)
                    {
                        FireBossWeapon(e, angleToPlayer);
                        e.FireTimer = Math.Max(0.75f, (1.55f - EraIndex * 0.10f) * loopRateMult);
                    }
                }
                else if (e.Kind == EnemyKind.SupplyPlane)
                {
                    e.X += (float)Math.Cos(e.Angle) * e.Speed * dt + worldShiftX * 0.65f;
                    e.Y += (float)Math.Sin(e.Angle) * e.Speed * dt + worldShiftY * 0.65f;
                    if (distToPlayer > 980f)
                    {
                        Enemies.RemoveAt(i);
                        continue;
                    }
                }
                else
                {
                    e.AiTimer -= dt;
                    if (e.Kind == EnemyKind.Formation && e.AiTimer > 0f)
                    {
                        // Hold clean formation line briefly before breaking into dogfight
                    }
                    else
                    {
                        float offset = distToPlayer < 160f ? 0.9f : (float)Math.Sin(GameTime * 1.8f + i) * 0.35f;
                        e.Angle = RotateToward(e.Angle, angleToPlayer + offset, CurrentEra.EnemyTurnRate * dt);
                    }

                    e.X += (float)Math.Cos(e.Angle) * e.Speed * dt + worldShiftX;
                    e.Y += (float)Math.Sin(e.Angle) * e.Speed * dt + worldShiftY;

                    // Despawn enemies left very far behind
                    if (distToPlayer > 880f)
                    {
                        if (e.Kind == EnemyKind.Formation && _formationRemaining.ContainsKey(e.FormationGroupId))
                        {
                            _formationRemaining.Remove(e.FormationGroupId);
                        }
                        Enemies.RemoveAt(i);
                        continue;
                    }

                    // Enemy attacks when inside viewport
                    e.FireTimer -= dt;
                    if (e.FireTimer <= 0f && Player.IsAlive && IsInsidePlayfield(e.X, e.Y, -10f))
                    {
                        FireEnemyWeapon(e, angleToPlayer);
                        e.FireTimer = CurrentEra.EnemyFireCooldown * loopRateMult * (0.75f + (float)_rng.NextDouble() * 0.65f);
                    }
                }
            }
        }

        private void FireEnemyWeapon(Enemy e, float angleToPlayer)
        {
            if (CurrentEra.IsSpace)
            {
                // UFO shoots glowing plasma orb
                EnemyProjectile p = new EnemyProjectile();
                p.Kind = ProjectileKind.PlasmaOrb;
                p.X = e.X;
                p.Y = e.Y;
                p.Angle = angleToPlayer;
                p.Speed = 245f + (LoopCount - 1) * 28f;
                p.Vx = (float)Math.Cos(p.Angle) * p.Speed;
                p.Vy = (float)Math.Sin(p.Angle) * p.Speed;
                p.Life = 4.0f;
                p.Radius = 7f;
                p.Shootable = true;
                EnemyProjectiles.Add(p);
                return;
            }

            if (CurrentEra.HasHomingMissiles && _rng.NextDouble() < 0.48)
            {
                EnemyProjectile m = new EnemyProjectile();
                m.Kind = ProjectileKind.HomingMissile;
                m.X = e.X;
                m.Y = e.Y;
                m.Angle = e.Angle;
                m.Speed = 195f + EraIndex * 14f + (LoopCount - 1) * 22f;
                m.Vx = (float)Math.Cos(m.Angle) * m.Speed;
                m.Vy = (float)Math.Sin(m.Angle) * m.Speed;
                m.Life = 4.6f;
                m.Radius = 8f;
                m.Shootable = true;
                EnemyProjectiles.Add(m);
                return;
            }

            if (CurrentEra.HasBombs && _rng.NextDouble() < 0.36)
            {
                EnemyProjectile b = new EnemyProjectile();
                b.Kind = ProjectileKind.Bomb;
                b.X = e.X;
                b.Y = e.Y;
                b.Vx = (float)Math.Cos(e.Angle) * (e.Speed * 0.55f);
                b.Vy = (float)Math.Sin(e.Angle) * (e.Speed * 0.45f) + 30f;
                b.Angle = (float)Math.Atan2(b.Vy, b.Vx);
                b.Life = 4.2f;
                b.Radius = 7f;
                b.Shootable = false;
                EnemyProjectiles.Add(b);
                return;
            }

            // Standard aimed bullet
            EnemyProjectile shot = new EnemyProjectile();
            shot.Kind = ProjectileKind.Bullet;
            shot.X = e.X;
            shot.Y = e.Y;
            shot.Angle = angleToPlayer + (float)(_rng.NextDouble() * 0.14 - 0.07);
            shot.Speed = 235f + EraIndex * 18f + (LoopCount - 1) * 25f;
            shot.Vx = (float)Math.Cos(shot.Angle) * shot.Speed;
            shot.Vy = (float)Math.Sin(shot.Angle) * shot.Speed;
            shot.Life = 3.8f;
            shot.Radius = 5f;
            shot.Shootable = false;
            EnemyProjectiles.Add(shot);
        }

        private void FireBossWeapon(Enemy boss, float angleToPlayer)
        {
            if (boss.Era == EraType.Era2001)
            {
                // Radial plasma ring + homing plasma
                int spokes = 6 + Math.Min(4, LoopCount - 1);
                for (int i = 0; i < spokes; i++)
                {
                    float ang = angleToPlayer + (float)(i * (Math.PI * 2.0 / spokes));
                    EnemyProjectile orb = new EnemyProjectile();
                    orb.Kind = ProjectileKind.PlasmaOrb;
                    orb.X = boss.X;
                    orb.Y = boss.Y;
                    orb.Angle = ang;
                    orb.Speed = 230f + (LoopCount - 1) * 25f;
                    orb.Vx = (float)Math.Cos(ang) * orb.Speed;
                    orb.Vy = (float)Math.Sin(ang) * orb.Speed;
                    orb.Life = 4.2f;
                    orb.Radius = 7.5f;
                    orb.Shootable = true;
                    EnemyProjectiles.Add(orb);
                }
                return;
            }

            // Spread fan of bullets
            int count = boss.Era >= EraType.Era1970 ? 3 : 2;
            float spread = 0.24f;
            for (int i = 0; i < count; i++)
            {
                float offset = (i - (count - 1) * 0.5f) * spread;
                EnemyProjectile p = new EnemyProjectile();
                p.Kind = ProjectileKind.Bullet;
                p.X = boss.X;
                p.Y = boss.Y;
                p.Angle = angleToPlayer + offset;
                p.Speed = 250f + EraIndex * 16f + (LoopCount - 1) * 24f;
                p.Vx = (float)Math.Cos(p.Angle) * p.Speed;
                p.Vy = (float)Math.Sin(p.Angle) * p.Speed;
                p.Life = 4.0f;
                p.Radius = 6f;
                p.Shootable = false;
                EnemyProjectiles.Add(p);
            }

            // Extra tracking missile for 1970 / 1982 bosses
            if (CurrentEra.HasHomingMissiles)
            {
                EnemyProjectile m = new EnemyProjectile();
                m.Kind = ProjectileKind.HomingMissile;
                m.X = boss.X;
                m.Y = boss.Y;
                m.Angle = angleToPlayer;
                m.Speed = 215f + (LoopCount - 1) * 22f;
                m.Vx = (float)Math.Cos(m.Angle) * m.Speed;
                m.Vy = (float)Math.Sin(m.Angle) * m.Speed;
                m.Life = 5.0f;
                m.Radius = 8.5f;
                m.Shootable = true;
                EnemyProjectiles.Add(m);
            }
        }

        private void UpdateEnemyProjectiles(float dt, float worldShiftX, float worldShiftY)
        {
            for (int i = EnemyProjectiles.Count - 1; i >= 0; i--)
            {
                EnemyProjectile p = EnemyProjectiles[i];
                p.Life -= dt;
                p.AnimPhase += dt * 14f;

                if (p.Kind == ProjectileKind.Bomb)
                {
                    // Gravity acceleration downward
                    p.Vy += 190f * dt;
                    p.Angle = (float)Math.Atan2(p.Vy, p.Vx);
                }
                else if (p.Kind == ProjectileKind.HomingMissile && Player.IsAlive)
                {
                    float targetAng = (float)Math.Atan2(PlayCenterY - p.Y, PlayCenterX - p.X);
                    p.Angle = RotateToward(p.Angle, targetAng, 1.85f * dt);
                    p.Vx = (float)Math.Cos(p.Angle) * p.Speed;
                    p.Vy = (float)Math.Sin(p.Angle) * p.Speed;

                    if (_rng.NextDouble() < 0.45)
                    {
                        SpawnSmokePuff(p.X - (float)Math.Cos(p.Angle) * 8f, p.Y - (float)Math.Sin(p.Angle) * 8f);
                    }
                }

                p.X += p.Vx * dt + worldShiftX;
                p.Y += p.Vy * dt + worldShiftY;

                float dx = p.X - PlayCenterX;
                float dy = p.Y - PlayCenterY;
                if (p.Life <= 0f || dx * dx + dy * dy > 820f * 820f)
                {
                    EnemyProjectiles.RemoveAt(i);
                }
            }
        }

        private void UpdateParachutists(float dt, float worldShiftX, float worldShiftY)
        {
            for (int i = Parachutists.Count - 1; i >= 0; i--)
            {
                Parachutist p = Parachutists[i];
                p.Life -= dt;
                p.SwayPhase += dt * 3.0f;
                p.X += (float)Math.Sin(p.SwayPhase) * 28f * dt + worldShiftX;
                p.Y += 42f * dt + worldShiftY;

                float dx = p.X - PlayCenterX;
                float dy = p.Y - PlayCenterY;
                if (p.Life <= 0f || dx * dx + dy * dy > 780f * 780f)
                {
                    Parachutists.RemoveAt(i);
                    ParachuteCombo = 0; // Missed a parachutist resets rescue chain
                }
            }
        }

        private void CheckCollisions()
        {
            // 1. Player bullets vs Enemies & shootable enemy projectiles
            for (int bi = PlayerBullets.Count - 1; bi >= 0; bi--)
            {
                PlayerBullet b = PlayerBullets[bi];
                bool bulletConsumed = false;

                for (int ei = Enemies.Count - 1; ei >= 0; ei--)
                {
                    Enemy e = Enemies[ei];
                    if (!e.Alive) continue;

                    float dx = b.X - e.X;
                    float dy = b.Y - e.Y;
                    float hitR = e.Radius + 6f;
                    if (dx * dx + dy * dy <= hitR * hitR)
                    {
                        bulletConsumed = true;
                        DamageEnemy(e);
                        break;
                    }
                }

                if (!bulletConsumed)
                {
                    for (int pi = EnemyProjectiles.Count - 1; pi >= 0; pi--)
                    {
                        EnemyProjectile ep = EnemyProjectiles[pi];
                        if (!ep.Shootable) continue;
                        float dx = b.X - ep.X;
                        float dy = b.Y - ep.Y;
                        float hitR = ep.Radius + 7f;
                        if (dx * dx + dy * dy <= hitR * hitR)
                        {
                            bulletConsumed = true;
                            SpawnExplosion(ep.X, ep.Y, Color.Orange, 10, false);
                            AddScore(100, ep.X, ep.Y, "+100", Color.LightYellow, 0.9f);
                            EnemyProjectiles.RemoveAt(pi);
                            if (_sound != null) _sound.PlayHit();
                            break;
                        }
                    }
                }

                if (bulletConsumed)
                {
                    PlayerBullets.RemoveAt(bi);
                }
            }

            if (!Player.IsAlive) return;

            // 2. Player vs Parachutists (Rescue!)
            for (int i = Parachutists.Count - 1; i >= 0; i--)
            {
                Parachutist p = Parachutists[i];
                float dx = PlayCenterX - p.X;
                float dy = PlayCenterY - p.Y;
                if (dx * dx + dy * dy <= 34f * 34f)
                {
                    ParachuteCombo = Math.Min(5, ParachuteCombo + 1);
                    int pts = ParachuteCombo * 1000;
                    AddScore(pts, p.X, p.Y, string.Format("RESCUE +{0}!", pts), Color.Gold, 1.25f);
                    SpawnSparkRing(p.X, p.Y, Color.Gold, 16);
                    if (_sound != null) _sound.PlayParachuteRescue(ParachuteCombo);
                    Parachutists.RemoveAt(i);
                }
            }

            if (Player.InvulnTimer > 0f) return;

            // 3. Player vs Enemy Projectiles
            for (int i = EnemyProjectiles.Count - 1; i >= 0; i--)
            {
                EnemyProjectile ep = EnemyProjectiles[i];
                float dx = PlayCenterX - ep.X;
                float dy = PlayCenterY - ep.Y;
                float hitR = PlayerRadius + ep.Radius - 3f;
                if (dx * dx + dy * dy <= hitR * hitR)
                {
                    EnemyProjectiles.RemoveAt(i);
                    KillPlayer();
                    return;
                }
            }

            // 4. Player vs Enemies
            for (int i = Enemies.Count - 1; i >= 0; i--)
            {
                Enemy e = Enemies[i];
                if (!e.Alive) continue;
                float dx = PlayCenterX - e.X;
                float dy = PlayCenterY - e.Y;
                float hitR = PlayerRadius + e.Radius - 4f;
                if (dx * dx + dy * dy <= hitR * hitR)
                {
                    if (e.Kind != EnemyKind.Boss)
                    {
                        e.Alive = false;
                        SpawnExplosion(e.X, e.Y, Color.OrangeRed, 18, false);
                    }
                    KillPlayer();
                    return;
                }
            }
        }

        private void DamageEnemy(Enemy e)
        {
            e.Hp--;
            e.HitFlash = 0.12f;

            if (e.Hp > 0)
            {
                SpawnExplosion(e.X + (float)(_rng.NextDouble() * 16 - 8), e.Y + (float)(_rng.NextDouble() * 16 - 8), Color.Yellow, 6, false);
                if (_sound != null) _sound.PlayHit();
                return;
            }

            e.Alive = false;

            if (e.Kind == EnemyKind.Boss)
            {
                int pts = CurrentEra.BossScore * LoopCount;
                AddScore(pts, e.X, e.Y, string.Format("BOSS +{0}!", pts), Color.Gold, 1.5f);
                SpawnExplosion(e.X, e.Y, Color.OrangeRed, 48, true);
                SpawnSparkRing(e.X, e.Y, Color.Yellow, 26);
                ScreenShake = 14f;
                if (_sound != null) _sound.PlayExplosion(true);

                // Wipe all remaining enemies & bullets for bonus!
                int clearBonus = 0;
                for (int i = 0; i < Enemies.Count; i++)
                {
                    Enemy other = Enemies[i];
                    if (other.Alive && other != e)
                    {
                        other.Alive = false;
                        SpawnExplosion(other.X, other.Y, Color.Orange, 12, false);
                        clearBonus += 100;
                    }
                }
                if (clearBonus > 0)
                {
                    AddScore(clearBonus, PlayCenterX, PlayCenterY - 45f, string.Format("CLEAR +{0}", clearBonus), Color.Cyan, 1.15f);
                }
                EnemyProjectiles.Clear();

                int nextIdx = (EraIndex + 1) % EraConfig.AllEras.Length;
                NextEraYear = EraConfig.AllEras[nextIdx].Year;
                Phase = GamePhase.Warping;
                PhaseTimer = 2.5f;
                if (_sound != null) _sound.PlayTimeWarp();
                return;
            }

            if (e.Kind == EnemyKind.SupplyPlane)
            {
                AddScore(1500, e.X, e.Y, "SUPPLY +1500!", Color.Gold, 1.2f);
                SpawnExplosion(e.X, e.Y, Color.OrangeRed, 28, true);
                ScreenShake = Math.Max(ScreenShake, 6f);
                if (_sound != null) _sound.PlayExplosion(true);
                return;
            }

            // Standard or Formation enemy
            EnemiesDestroyedInEra++;
            int basePts = 100 + EraIndex * 20;
            AddScore(basePts, e.X, e.Y, string.Format("+{0}", basePts), Color.White, 0.92f);
            SpawnExplosion(e.X, e.Y, Color.OrangeRed, 16, false);
            if (_sound != null) _sound.PlayExplosion(false);

            if (e.Kind == EnemyKind.Formation && _formationRemaining.ContainsKey(e.FormationGroupId))
            {
                int rem = _formationRemaining[e.FormationGroupId] - 1;
                if (rem <= 0)
                {
                    _formationRemaining.Remove(e.FormationGroupId);
                    AddScore(2000, e.X, e.Y - 22f, "SQUADRON +2000!", Color.Yellow, 1.3f);
                    SpawnSparkRing(e.X, e.Y, Color.Yellow, 16);
                    if (_sound != null) _sound.PlayParachuteRescue(3);
                }
                else
                {
                    _formationRemaining[e.FormationGroupId] = rem;
                }
            }
        }

        private void KillPlayer()
        {
            Player.IsAlive = false;
            Player.RespawnTimer = 1.6f;
            Lives--;
            ParachuteCombo = 0;
            ScreenShake = 12f;
            SpawnExplosion(PlayCenterX, PlayCenterY, Color.Cyan, 34, true);
            SpawnExplosion(PlayCenterX, PlayCenterY, Color.OrangeRed, 24, false);
            if (_sound != null) _sound.PlayPlayerDeath();
        }

        private void AddScore(int points, float x, float y, string label, Color color, float scale)
        {
            Score += points;
            if (Score > HighScore)
            {
                HighScore = Score;
                NewHighScoreAchieved = true;
                SaveHighScore();
            }

            if (Score >= _nextExtraLifeScore)
            {
                Lives = Math.Min(6, Lives + 1);
                _nextExtraLifeScore = _nextExtraLifeScore == 10000 ? 50000 : _nextExtraLifeScore + 50000;
                SpawnFloatingText(PlayCenterX, PlayCenterY - 52f, "1UP!", Color.LimeGreen, 1.5f);
                if (_sound != null) _sound.PlayExtraLife();
            }

            if (!string.IsNullOrEmpty(label))
            {
                SpawnFloatingText(x, y, label, color, scale);
            }
        }

        private void SpawnFloatingText(float x, float y, string text, Color color, float scale)
        {
            FloatingText ft = new FloatingText();
            ft.X = x;
            ft.Y = y;
            ft.Text = text;
            ft.Color = color;
            ft.Life = 1.05f;
            ft.MaxLife = 1.05f;
            ft.Scale = scale;
            FloatingTexts.Add(ft);
        }

        private void SpawnExplosion(float x, float y, Color primaryColor, int count, bool includeRing)
        {
            if (includeRing)
            {
                Particle ring = new Particle();
                ring.X = x;
                ring.Y = y;
                ring.Size = 14f;
                ring.Life = 0.45f;
                ring.MaxLife = 0.45f;
                ring.Color = Color.Yellow;
                ring.IsRing = true;
                Particles.Add(ring);
            }

            for (int i = 0; i < count; i++)
            {
                float ang = (float)(_rng.NextDouble() * Math.PI * 2.0);
                float spd = 50f + (float)_rng.NextDouble() * (includeRing ? 240f : 150f);
                Particle p = new Particle();
                p.X = x;
                p.Y = y;
                p.Vx = (float)Math.Cos(ang) * spd;
                p.Vy = (float)Math.Sin(ang) * spd;
                p.Size = 3f + (float)_rng.NextDouble() * 5.5f;
                p.MaxLife = 0.25f + (float)_rng.NextDouble() * 0.42f;
                p.Life = p.MaxLife;
                int c = i % 3;
                p.Color = c == 0 ? primaryColor : (c == 1 ? Color.Yellow : Color.White);
                Particles.Add(p);
            }
        }

        private void SpawnSparkRing(float x, float y, Color color, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float ang = (float)(i * Math.PI * 2.0 / count);
                Particle p = new Particle();
                p.X = x;
                p.Y = y;
                p.Vx = (float)Math.Cos(ang) * 165f;
                p.Vy = (float)Math.Sin(ang) * 165f;
                p.Size = 4f;
                p.MaxLife = 0.45f;
                p.Life = p.MaxLife;
                p.Color = color;
                Particles.Add(p);
            }
        }

        private void SpawnSmokePuff(float x, float y)
        {
            if (Particles.Count > 260) return;
            Particle p = new Particle();
            p.X = x;
            p.Y = y;
            p.Vx = (float)(_rng.NextDouble() * 20 - 10);
            p.Vy = (float)(_rng.NextDouble() * 20 - 10);
            p.Size = 3.5f;
            p.MaxLife = 0.28f;
            p.Life = p.MaxLife;
            p.Color = Color.FromArgb(190, 235, 235, 235);
            Particles.Add(p);
        }

        private void UpdateParticles(float dt, float worldShiftX, float worldShiftY)
        {
            for (int i = Particles.Count - 1; i >= 0; i--)
            {
                Particle p = Particles[i];
                p.Life -= dt;
                if (p.Life <= 0f)
                {
                    Particles.RemoveAt(i);
                    continue;
                }

                if (p.IsRing)
                {
                    p.Size += 220f * dt;
                    p.X += worldShiftX * 0.7f;
                    p.Y += worldShiftY * 0.7f;
                }
                else
                {
                    p.X += p.Vx * dt + worldShiftX * 0.7f;
                    p.Y += p.Vy * dt + worldShiftY * 0.7f;
                    p.Vx *= (1f - 2.2f * dt);
                    p.Vy *= (1f - 2.2f * dt);
                }
            }
        }

        private void UpdateFloatingTexts(float dt, float worldShiftX, float worldShiftY)
        {
            for (int i = FloatingTexts.Count - 1; i >= 0; i--)
            {
                FloatingText ft = FloatingTexts[i];
                ft.Life -= dt;
                if (ft.Life <= 0f)
                {
                    FloatingTexts.RemoveAt(i);
                    continue;
                }
                ft.Y -= 32f * dt;
                ft.X += worldShiftX * 0.35f;
                ft.Y += worldShiftY * 0.35f;
            }
        }

        private bool IsInsidePlayfield(float x, float y, float pad)
        {
            return x >= pad && x <= LogicalWidth - pad && y >= HudTopHeight + pad && y <= LogicalHeight - HudBottomHeight - pad;
        }

        private static float RotateToward(float current, float target, float maxStep)
        {
            float diff = target - current;
            while (diff > (float)Math.PI) diff -= (float)(Math.PI * 2.0);
            while (diff < -(float)Math.PI) diff += (float)(Math.PI * 2.0);
            if (Math.Abs(diff) <= maxStep) return target;
            return current + Math.Sign(diff) * maxStep;
        }
    }
}
