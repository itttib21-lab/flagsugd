using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace ToiletCity
{
    /// <summary>
    /// Owns the authoritative health of every building. Clients keep an identical
    /// procedural city locally and read this NetworkList for damage/collapse state.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkGameManager : NetworkBehaviour
    {
        public static NetworkGameManager Singleton { get; private set; }

        private readonly Dictionary<ulong, float> _lastBuildingDamage = new Dictionary<ulong, float>();

        public NetworkList<BuildingState> BuildingStates = new NetworkList<BuildingState>();

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();

            if (Singleton != null && Singleton != this)
            {
                if (IsServer)
                {
                    NetworkObject.Despawn();
                }

                return;
            }

            Singleton = this;

            if (IsServer)
            {
                BuildingStates.Clear();
                CityGenerator city = CityGenerator.Instance;
                if (city != null)
                {
                    for (int i = 0; i < city.Buildings.Count; i++)
                    {
                        BuildingStates.Add(new BuildingState(i, GameRules.MaximumBuildingHealth));
                    }
                }
            }
        }

        public override void OnNetworkDespawn()
        {
            if (Singleton == this)
            {
                Singleton = null;
            }

            _lastBuildingDamage.Clear();
            base.OnNetworkDespawn();
        }

        public void ApplyBuildingDamage(ulong attackerClientId, int buildingId, int requestedDamage)
        {
            if (!IsServer || buildingId < 0 || buildingId >= BuildingStates.Count)
            {
                return;
            }

            if (_lastBuildingDamage.TryGetValue(attackerClientId, out float lastTime) && Time.time - lastTime < 0.08f)
            {
                return;
            }

            _lastBuildingDamage[attackerClientId] = Time.time;
            int damage = Mathf.Clamp(requestedDamage, 1, 80);
            BuildingState state = BuildingStates[buildingId];
            if (state.Collapsed)
            {
                return;
            }

            state.Health = Mathf.Max(0, state.Health - damage);
            BuildingStates[buildingId] = state;
        }
    }
}
