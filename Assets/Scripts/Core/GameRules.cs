using UnityEngine;

namespace ToiletCity
{
    public static class GameRules
    {
        public const int ServerPort = 7777;
        public const int MaxPlayers = 16;
        public const float RespawnDelay = 3f;
        public const float MovementPacketRate = 20f;
        public const float MaximumMovementDistance = 12f;
        public const int MaximumBuildingHealth = 180;

        public static readonly Vector3 CityHalfExtents = new Vector3(86f, 0f, 86f);

        public static CharacterStats GetStats(CharacterClass characterClass)
        {
            switch (characterClass)
            {
                case CharacterClass.Toilet:
                    return new CharacterStats
                    {
                        MaxHealth = 140,
                        Speed = 5.4f,
                        SprintMultiplier = 1.45f,
                        MeleeDamage = 38,
                        RangedDamage = 0,
                        MeleeCooldown = 0.65f,
                        RangedCooldown = 0f,
                        MeleeRange = 2.8f,
                        Color = new Color(0.92f, 0.94f, 1f)
                    };
                case CharacterClass.Speakerman:
                    return new CharacterStats
                    {
                        MaxHealth = 100,
                        Speed = 6.3f,
                        SprintMultiplier = 1.5f,
                        MeleeDamage = 18,
                        RangedDamage = 22,
                        MeleeCooldown = 0.5f,
                        RangedCooldown = 0.38f,
                        MeleeRange = 2.4f,
                        Color = new Color(0.93f, 0.72f, 0.12f)
                    };
                case CharacterClass.Cameraman:
                default:
                    return new CharacterStats
                    {
                        MaxHealth = 100,
                        Speed = 5.8f,
                        SprintMultiplier = 1.5f,
                        MeleeDamage = 20,
                        RangedDamage = 26,
                        MeleeCooldown = 0.55f,
                        RangedCooldown = 0.24f,
                        MeleeRange = 2.5f,
                        Color = new Color(0.16f, 0.48f, 0.72f)
                    };
            }
        }

        public static Vector3 ClampToCity(Vector3 position)
        {
            position.x = Mathf.Clamp(position.x, -CityHalfExtents.x, CityHalfExtents.x);
            position.z = Mathf.Clamp(position.z, -CityHalfExtents.z, CityHalfExtents.z);
            position.y = Mathf.Max(position.y, -10f);
            return position;
        }
    }

    public struct CharacterStats
    {
        public int MaxHealth;
        public float Speed;
        public float SprintMultiplier;
        public int MeleeDamage;
        public int RangedDamage;
        public float MeleeCooldown;
        public float RangedCooldown;
        public float MeleeRange;
        public Color Color;
    }
}
