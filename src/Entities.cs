using System.Drawing;

namespace TimePilot
{
    public enum EnemyKind
    {
        Standard,
        Formation,
        SupplyPlane,
        Boss
    }

    public enum ProjectileKind
    {
        Bullet,
        Bomb,
        HomingMissile,
        PlasmaOrb
    }

    public sealed class PlayerState
    {
        public float Angle;          // Radians (0 = right, -PI/2 = up)
        public float TargetAngle;    // Desired heading from input
        public float Speed;          // Current airspeed
        public float FireCooldown;
        public float InvulnTimer;
        public float RespawnTimer;
        public bool IsAlive;
        public float ThrustAnim;

        public PlayerState()
        {
            Angle = -(float)(System.Math.PI * 0.5);
            TargetAngle = Angle;
            Speed = 240f;
            IsAlive = true;
        }
    }

    public sealed class PlayerBullet
    {
        public float X;
        public float Y;
        public float Vx;
        public float Vy;
        public float Life;
        public float Angle;
    }

    public sealed class Enemy
    {
        public EnemyKind Kind;
        public EraType Era;
        public float X;
        public float Y;
        public float Angle;
        public float Speed;
        public float Radius;
        public int Hp;
        public int MaxHp;
        public float FireTimer;
        public float AiTimer;
        public float HitFlash;
        public int FormationGroupId;
        public float AnimPhase;
        public bool Alive;
    }

    public sealed class EnemyProjectile
    {
        public ProjectileKind Kind;
        public float X;
        public float Y;
        public float Vx;
        public float Vy;
        public float Angle;
        public float Speed;
        public float Life;
        public float Radius;
        public bool Shootable;
        public float AnimPhase;
    }

    public sealed class Parachutist
    {
        public float X;
        public float Y;
        public float SwayPhase;
        public float Life;
        public bool Alive;
    }

    public sealed class BackdropObject
    {
        public float X;
        public float Y;
        public float Size;
        public int Layer;     // 0 = far, 1 = mid, 2 = near
        public int Variant;
        public float Rotation;
        public float RotSpeed;
    }

    public sealed class Particle
    {
        public float X;
        public float Y;
        public float Vx;
        public float Vy;
        public float Size;
        public float Life;
        public float MaxLife;
        public Color Color;
        public bool IsRing;
    }

    public sealed class FloatingText
    {
        public float X;
        public float Y;
        public string Text;
        public Color Color;
        public float Life;
        public float MaxLife;
        public float Scale;
    }
}
