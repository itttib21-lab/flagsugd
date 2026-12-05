using Unity.Netcode;
using UnityEngine;

namespace ToiletCity
{
    /// <summary>
    /// Authoritative, replicated state for one building. NetworkList keeps the state
    /// in sync for clients that join after the building has already been damaged.
    /// </summary>
    public struct BuildingState : INetworkSerializable, System.IEquatable<BuildingState>
    {
        public int Id;
        public int Health;

        public BuildingState(int id, int health)
        {
            Id = id;
            Health = Mathf.Max(0, health);
        }

        public bool Collapsed => Health <= 0;

        public void NetworkSerialize<T>(in NetworkSerializer serializer) where T : struct, INetworkSerializer<T>
        {
            serializer.SerializeValue(ref Id);
            serializer.SerializeValue(ref Health);
        }

        public bool Equals(BuildingState other)
        {
            return Id == other.Id && Health == other.Health;
        }

        public override bool Equals(object obj)
        {
            return obj is BuildingState other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (Id * 397) ^ Health;
            }
        }
    }
}
