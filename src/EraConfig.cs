using System.Drawing;

namespace TimePilot
{
    public enum EraType
    {
        Era1910 = 0,
        Era1940 = 1,
        Era1970 = 2,
        Era1982 = 3,
        Era2001 = 4
    }

    public sealed class EraConfig
    {
        public EraType Type { get; private set; }
        public int Year { get; private set; }
        public string Title { get; private set; }
        public string BossName { get; private set; }
        public int EnemyQuota { get; private set; }
        public float EnemySpeed { get; private set; }
        public float EnemyTurnRate { get; private set; }
        public float EnemyFireCooldown { get; private set; }
        public int BossMaxHp { get; private set; }
        public float BossSpeed { get; private set; }
        public int BossScore { get; private set; }
        public bool IsSpace { get; private set; }
        public bool HasBombs { get; private set; }
        public bool HasHomingMissiles { get; private set; }
        public bool HasSupplyPlane { get; private set; }

        public Color SkyTop { get; private set; }
        public Color SkyBottom { get; private set; }
        public Color CloudFar { get; private set; }
        public Color CloudMid { get; private set; }
        public Color CloudNear { get; private set; }
        public Color AccentColor { get; private set; }

        public static readonly EraConfig[] AllEras = new EraConfig[]
        {
            new EraConfig
            {
                Type = EraType.Era1910,
                Year = 1910,
                Title = "AGE OF BIPLANES",
                BossName = "ZEPPELIN BLIMP",
                EnemyQuota = 32,
                EnemySpeed = 148f,
                EnemyTurnRate = 2.1f,
                EnemyFireCooldown = 2.4f,
                BossMaxHp = 10,
                BossSpeed = 88f,
                BossScore = 3000,
                IsSpace = false,
                HasBombs = true,
                HasHomingMissiles = false,
                HasSupplyPlane = false,
                SkyTop = Color.FromArgb(24, 114, 214),
                SkyBottom = Color.FromArgb(52, 152, 238),
                CloudFar = Color.FromArgb(75, 220, 240, 255),
                CloudMid = Color.FromArgb(145, 242, 249, 255),
                CloudNear = Color.FromArgb(205, 255, 255, 255),
                AccentColor = Color.FromArgb(255, 216, 77)
            },
            new EraConfig
            {
                Type = EraType.Era1940,
                Year = 1940,
                Title = "AGE OF MONOPLANES",
                BossName = "B-25 BOMBER",
                EnemyQuota = 36,
                EnemySpeed = 178f,
                EnemyTurnRate = 2.45f,
                EnemyFireCooldown = 2.05f,
                BossMaxHp = 12,
                BossSpeed = 112f,
                BossScore = 4000,
                IsSpace = false,
                HasBombs = true,
                HasHomingMissiles = false,
                HasSupplyPlane = true,
                SkyTop = Color.FromArgb(30, 108, 78),
                SkyBottom = Color.FromArgb(62, 146, 106),
                CloudFar = Color.FromArgb(70, 210, 244, 218),
                CloudMid = Color.FromArgb(135, 234, 250, 234),
                CloudNear = Color.FromArgb(195, 250, 255, 244),
                AccentColor = Color.FromArgb(255, 174, 66)
            },
            new EraConfig
            {
                Type = EraType.Era1970,
                Year = 1970,
                Title = "AGE OF HELICOPTERS",
                BossName = "CH-47 CHINOOK",
                EnemyQuota = 40,
                EnemySpeed = 192f,
                EnemyTurnRate = 2.85f,
                EnemyFireCooldown = 1.9f,
                BossMaxHp = 14,
                BossSpeed = 118f,
                BossScore = 5000,
                IsSpace = false,
                HasBombs = false,
                HasHomingMissiles = true,
                HasSupplyPlane = true,
                SkyTop = Color.FromArgb(34, 54, 104),
                SkyBottom = Color.FromArgb(68, 96, 152),
                CloudFar = Color.FromArgb(68, 198, 210, 240),
                CloudMid = Color.FromArgb(128, 224, 228, 246),
                CloudNear = Color.FromArgb(182, 246, 236, 228),
                AccentColor = Color.FromArgb(118, 230, 255)
            },
            new EraConfig
            {
                Type = EraType.Era1982,
                Year = 1982,
                Title = "AGE OF JETS",
                BossName = "B-52 STRATOFORTRESS",
                EnemyQuota = 44,
                EnemySpeed = 232f,
                EnemyTurnRate = 3.1f,
                EnemyFireCooldown = 1.65f,
                BossMaxHp = 16,
                BossSpeed = 138f,
                BossScore = 6000,
                IsSpace = false,
                HasBombs = false,
                HasHomingMissiles = true,
                HasSupplyPlane = false,
                SkyTop = Color.FromArgb(74, 34, 88),
                SkyBottom = Color.FromArgb(142, 62, 104),
                CloudFar = Color.FromArgb(68, 238, 178, 210),
                CloudMid = Color.FromArgb(128, 250, 202, 212),
                CloudNear = Color.FromArgb(185, 255, 226, 214),
                AccentColor = Color.FromArgb(255, 112, 168)
            },
            new EraConfig
            {
                Type = EraType.Era2001,
                Year = 2001,
                Title = "AGE OF UFOS",
                BossName = "ALIEN MOTHERSHIP",
                EnemyQuota = 48,
                EnemySpeed = 246f,
                EnemyTurnRate = 3.5f,
                EnemyFireCooldown = 1.45f,
                BossMaxHp = 20,
                BossSpeed = 132f,
                BossScore = 8000,
                IsSpace = true,
                HasBombs = false,
                HasHomingMissiles = true,
                HasSupplyPlane = false,
                SkyTop = Color.FromArgb(8, 10, 26),
                SkyBottom = Color.FromArgb(18, 16, 46),
                CloudFar = Color.FromArgb(120, 150, 175, 220),
                CloudMid = Color.FromArgb(175, 165, 185, 230),
                CloudNear = Color.FromArgb(225, 210, 220, 245),
                AccentColor = Color.FromArgb(110, 255, 186)
            }
        };
    }
}
