using System.Collections;
using Unity.Netcode;
using UnityEngine;

namespace ToiletCity
{
    /// <summary>
    /// Client-predicted movement with server validation and authoritative combat.
    /// Position, health, class and score are NetworkVariables; all damage decisions
    /// happen on the server to prevent client-side cheating.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class NetworkPlayer : NetworkBehaviour
    {
        public static NetworkPlayer Local { get; private set; }

        private readonly NetworkVariable<Vector3> _syncedPosition = new NetworkVariable<Vector3>(
            Vector3.zero,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<float> _syncedYaw = new NetworkVariable<float>(
            0f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<float> _syncedSpeed = new NetworkVariable<float>(
            0f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<int> _syncedClass = new NetworkVariable<int>(
            (int)CharacterClass.Cameraman,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<int> _health = new NetworkVariable<int>(
            100,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<int> _kills = new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<int> _deaths = new NetworkVariable<int>(
            0,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server);

        private CharacterController _controller;
        private NetworkAvatar _avatar;
        private Camera _camera;
        private VRPlayerRig _vrRig;

        private float _yaw;
        private float _pitch = -12f;
        private float _verticalVelocity;
        private float _nextStateSend;
        private float _horizontalSpeed;
        private bool _sprinting;
        private bool _deadStateApplied;

        private Vector3 _remotePosition;
        private Vector3 _previousRemotePosition;
        private float _serverLastMelee = -10f;
        private float _serverLastRanged = -10f;
        private float _serverLastClassChange = -10f;
        private Coroutine _respawnRoutine;

        public CharacterClass Class => (CharacterClass)_syncedClass.Value;
        public int Health => _health.Value;
        public int MaxHealth => GameRules.GetStats(Class).MaxHealth;
        public int Kills => _kills.Value;
        public int Deaths => _deaths.Value;
        public bool IsDead => _health.Value <= 0;
        public bool IsVRActive => _vrRig != null && _vrRig.IsActive;

        public override void OnNetworkSpawn()
        {
            base.OnNetworkSpawn();
            gameObject.layer = 2;
            _controller = GetComponent<CharacterController>();
            _controller.height = 2f;
            _controller.radius = 0.42f;
            _controller.center = new Vector3(0f, 1f, 0f);
            _controller.stepOffset = 0.35f;
            _controller.skinWidth = 0.035f;

            _remotePosition = _syncedPosition.Value;
            _previousRemotePosition = _remotePosition;
            _syncedClass.OnValueChanged += OnClassChanged;
            SetupAvatar();

            if (IsServer)
            {
                Vector3 spawn = CityGenerator.Instance != null
                    ? CityGenerator.Instance.GetSpawnPoint((int)OwnerClientId)
                    : new Vector3(0f, 0.40f, 0f);
                _syncedPosition.Value = spawn;
                transform.position = spawn;
                _health.Value = GameRules.GetStats(Class).MaxHealth;
                transform.rotation = Quaternion.Euler(0f, Random.Range(-180f, 180f), 0f);
                _syncedYaw.Value = transform.eulerAngles.y;
            }

            if (IsOwner)
            {
                Local = this;
                _yaw = _syncedYaw.Value;
                _pitch = -12f;
                _controller.enabled = !IsDead;
                SetupDesktopCamera();
                _avatar.SetFirstPersonHidden(true);
                int preferredClass = PlayerPrefs.GetInt("ToiletCityClass", (int)CharacterClass.Cameraman);
                if (preferredClass >= 0 && preferredClass <= 2 && preferredClass != _syncedClass.Value)
                {
                    RequestClassServerRpc(preferredClass);
                }

                GameEvents.ShowNotice($"Вы играете за: {GetClassName(Class)}");
            }
            else
            {
                transform.position = _syncedPosition.Value;
                transform.rotation = Quaternion.Euler(0f, _syncedYaw.Value, 0f);
                _avatar.SetFirstPersonHidden(false);
            }
        }

        public override void OnNetworkDespawn()
        {
            _syncedClass.OnValueChanged -= OnClassChanged;
            if (Local == this)
            {
                Local = null;
            }

            base.OnNetworkDespawn();
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            _avatar.SetDead(IsDead);

            if (IsOwner)
            {
                if (IsDead)
                {
                    ApplyDeathState();
                    return;
                }

                if (_deadStateApplied)
                {
                    ApplyRespawnState();
                }

                if (IsVRActive)
                {
                    _horizontalSpeed = _syncedSpeed.Value;
                }
                else
                {
                    UpdateDesktopMovement();
                }

                if (Time.time >= _nextStateSend)
                {
                    _nextStateSend = Time.time + 1f / GameRules.MovementPacketRate;
                    SubmitStateServerRpc(transform.position, _yaw, _pitch, _horizontalSpeed, _sprinting);
                }
            }
            else
            {
                UpdateRemotePlayer(Time.deltaTime);
            }
        }

        private void UpdateDesktopMovement()
        {
            bool inputEnabled = !GameBootstrap.MenuOpen && Cursor.lockState == CursorLockMode.Locked && !IsDead;
            Vector2 input = Vector2.zero;
            _sprinting = false;

            if (inputEnabled)
            {
                _yaw += Input.GetAxisRaw("Mouse X") * 2.2f;
                _pitch -= Input.GetAxisRaw("Mouse Y") * 2.2f;
                _pitch = Mathf.Clamp(_pitch, -72f, 72f);

                input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
                if (input.sqrMagnitude > 1f)
                {
                    input.Normalize();
                }

                _sprinting = Input.GetKey(KeyCode.LeftShift) && input.sqrMagnitude > 0.1f;

                if (Input.GetKeyDown(KeyCode.Space) && _controller.isGrounded)
                {
                    _verticalVelocity = 6.2f;
                }

                if (Input.GetMouseButtonDown(0))
                {
                    RequestMelee();
                }

                if (Input.GetMouseButtonDown(1))
                {
                    RequestRanged();
                }
            }

            MoveCharacter(input, _yaw, _sprinting);
            UpdateDesktopCamera();
        }

        private void MoveCharacter(Vector2 input, float yaw, bool sprinting)
        {
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            Vector3 direction = rotation * new Vector3(input.x, 0f, input.y);
            CharacterStats stats = GameRules.GetStats(Class);
            float speed = stats.Speed * (sprinting ? stats.SprintMultiplier : 1f);
            if (Input.GetKey(KeyCode.LeftControl))
            {
                speed *= 0.55f;
                direction *= 0.7f;
            }

            _horizontalSpeed = direction.magnitude * speed;

            if (_controller.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }

            _verticalVelocity -= 18f * Time.deltaTime;
            Vector3 velocity = direction * speed + Vector3.up * _verticalVelocity;
            _controller.Move(velocity * Time.deltaTime);

            Vector3 clamped = GameRules.ClampToCity(transform.position);
            if ((clamped - transform.position).sqrMagnitude > 0.0001f)
            {
                _controller.enabled = false;
                transform.position = clamped;
                _controller.enabled = true;
            }
        }

        private void UpdateRemotePlayer(float deltaTime)
        {
            _previousRemotePosition = transform.position;
            float smoothing = 1f - Mathf.Exp(-16f * deltaTime);
            transform.position = Vector3.Lerp(transform.position, _syncedPosition.Value, smoothing);
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                Quaternion.Euler(0f, _syncedYaw.Value, 0f),
                smoothing);
            float speed = Vector3.Distance(_previousRemotePosition, transform.position) / Mathf.Max(deltaTime, 0.001f);
            _avatar.Animate(speed, deltaTime);
        }

        private void SetupAvatar()
        {
            if (_avatar == null)
            {
                _avatar = gameObject.AddComponent<NetworkAvatar>();
            }

            _avatar.Build(Class);
        }

        private void OnClassChanged(int previous, int current)
        {
            SetupAvatar();
            if (IsOwner)
            {
                _avatar.SetFirstPersonHidden(true);
            }
        }

        private void SetupDesktopCamera()
        {
            if (_camera != null)
            {
                return;
            }

            GameObject cameraObject = new GameObject("DesktopCamera");
            cameraObject.transform.SetParent(transform, false);
            cameraObject.tag = "MainCamera";
            _camera = cameraObject.AddComponent<Camera>();
            _camera.nearClipPlane = 0.08f;
            _camera.farClipPlane = 260f;
            _camera.fieldOfView = 68f;
            _camera.backgroundColor = new Color(0.63f, 0.70f, 0.77f);
            _camera.enabled = true;
            cameraObject.AddComponent<AudioListener>();
            UpdateDesktopCamera();
        }

        private void UpdateDesktopCamera()
        {
            if (_camera == null || _camera.enabled == false)
            {
                return;
            }

            Vector3 target = transform.position + Vector3.up * 1.5f;
            Quaternion lookRotation = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 forward = lookRotation * Vector3.forward;
            Vector3 desired = target - forward * 4.6f;
            Vector3 offset = desired - target;
            float distance = offset.magnitude;

            if (Physics.Raycast(target, offset.normalized, out RaycastHit hit, distance, ~(1 << 2)))
            {
                _camera.transform.position = target + offset.normalized * Mathf.Max(0.35f, hit.distance - 0.22f);
            }
            else
            {
                _camera.transform.position = desired;
            }

            _camera.transform.rotation = lookRotation;
        }

        private void ApplyDeathState()
        {
            _controller.enabled = false;
            if (!_deadStateApplied)
            {
                _deadStateApplied = true;
                _horizontalSpeed = 0f;
                if (_camera != null)
                {
                    _camera.transform.position = transform.position + Vector3.up * 2.6f;
                    _camera.transform.rotation = Quaternion.Euler(55f, _yaw, 0f);
                }

                if (IsOwner)
                {
                    GameEvents.ShowNotice("Вы выведены из строя. Возрождение через 3 секунды...");
                }
            }
        }

        private void ApplyRespawnState()
        {
            _deadStateApplied = false;
            _verticalVelocity = 0f;
            _controller.enabled = false;
            transform.position = _syncedPosition.Value;
            _yaw = _syncedYaw.Value;
            _controller.enabled = true;
            if (_camera != null)
            {
                _camera.enabled = !IsVRActive;
            }

            GameEvents.ShowNotice("Возрождение!");
        }

        public void RequestMelee()
        {
            if (IsOwner && IsSpawned && !IsDead)
            {
                RequestMeleeServerRpc();
            }
        }

        public void RequestRanged()
        {
            if (!IsOwner || !IsSpawned || IsDead)
            {
                return;
            }

            Vector3 origin;
            Vector3 direction;
            if (IsVRActive && _vrRig != null)
            {
                _vrRig.GetAim(out origin, out direction);
            }
            else if (_camera != null)
            {
                origin = _camera.transform.position;
                direction = _camera.transform.forward;
            }
            else
            {
                origin = transform.position + Vector3.up * 1.5f;
                direction = Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;
            }

            RequestRangedServerRpc(origin, direction);
        }

        public void MoveFromVR(Vector2 input, float yaw, bool sprinting)
        {
            if (!IsOwner || IsDead)
            {
                return;
            }

            _yaw = yaw;
            _sprinting = sprinting;
            MoveCharacter(input, yaw, sprinting);
        }

        public void ToggleVR()
        {
            if (!IsOwner || !IsSpawned)
            {
                GameEvents.ShowNotice("Сначала подключитесь к игре.");
                return;
            }

            if (IsVRActive)
            {
                StopVR();
                return;
            }

            if (_vrRig == null)
            {
                _vrRig = gameObject.AddComponent<VRPlayerRig>();
            }

            _vrRig.Initialize(this);
        }

        private void StopVR()
        {
            if (_vrRig != null)
            {
                _vrRig.Shutdown();
            }

            if (_camera != null)
            {
                _camera.enabled = true;
            }

            Cursor.lockState = GameBootstrap.MenuOpen ? CursorLockMode.None : CursorLockMode.Locked;
            GameEvents.ShowNotice("VR выключен. Управление с монитора восстановлено.");
        }

        [ServerRpc(RequireOwnership = true, Delivery = RpcDelivery.Unreliable)]
        private void SubmitStateServerRpc(Vector3 position, float yaw, float pitch, float speed, bool sprinting)
        {
            if (IsDead)
            {
                return;
            }

            Vector3 current = _syncedPosition.Value;
            if (Vector3.Distance(current, position) > GameRules.MaximumMovementDistance)
            {
                position = current;
            }

            position = GameRules.ClampToCity(position);
            transform.position = position;
            transform.rotation = Quaternion.Euler(0f, Mathf.Repeat(yaw, 360f), 0f);
            _syncedPosition.Value = position;
            _syncedYaw.Value = Mathf.Repeat(yaw, 360f);
            _syncedSpeed.Value = Mathf.Clamp(speed, 0f, 14f);
            _sprinting = sprinting;
        }

        [ServerRpc(RequireOwnership = true)]
        private void RequestClassServerRpc(int classId)
        {
            if (classId < 0 || classId > 2 || Time.time - _serverLastClassChange < 0.75f)
            {
                return;
            }

            _serverLastClassChange = Time.time;
            float healthRatio = _health.Value / (float)GameRules.GetStats(Class).MaxHealth;
            _syncedClass.Value = classId;
            _health.Value = Mathf.CeilToInt(healthRatio * GameRules.GetStats((CharacterClass)classId).MaxHealth);
        }

        public void SelectClass(CharacterClass characterClass)
        {
            if (IsOwner && IsSpawned)
            {
                RequestClassServerRpc((int)characterClass);
            }
        }

        [ServerRpc(RequireOwnership = true)]
        private void RequestMeleeServerRpc()
        {
            if (IsDead || Time.time - _serverLastMelee < GameRules.GetStats(Class).MeleeCooldown)
            {
                return;
            }

            _serverLastMelee = Time.time;
            CharacterStats stats = GameRules.GetStats(Class);
            Vector3 origin = _syncedPosition.Value + Vector3.up * 1.2f;
            Quaternion rotation = Quaternion.Euler(0f, _syncedYaw.Value, 0f);
            Vector3 forward = rotation * Vector3.forward;

            Vector3 meleeCenter = origin + forward * 0.9f;
            Collider[] hits = Physics.OverlapSphere(meleeCenter, stats.MeleeRange, ~0);
            NetworkPlayer target = null;
            DestructibleBuilding targetBuilding = null;
            float closest = float.MaxValue;
            float closestBuilding = float.MaxValue;

            foreach (Collider hit in hits)
            {
                NetworkPlayer candidate = hit.GetComponentInParent<NetworkPlayer>();
                if (candidate != null)
                {
                    if (candidate == this || candidate.IsDead)
                    {
                        continue;
                    }

                    Vector3 toTarget = candidate.transform.position - _syncedPosition.Value;
                    toTarget.y = 0f;
                    if (Vector3.Angle(forward, toTarget.normalized) > 65f)
                    {
                        continue;
                    }

                    float distance = toTarget.magnitude;
                    if (distance < closest)
                    {
                        closest = distance;
                        target = candidate;
                    }

                    continue;
                }

                DestructibleBuilding building = hit.GetComponentInParent<DestructibleBuilding>();
                if (building != null && !building.IsCollapsed)
                {
                    float distance = Vector3.Distance(meleeCenter, hit.collider.ClosestPoint(meleeCenter));
                    if (distance < closestBuilding)
                    {
                        closestBuilding = distance;
                        targetBuilding = building;
                    }
                }
            }

            if (target != null)
            {
                target.TakeDamage(this, stats.MeleeDamage);
                CombatEffects.SpawnImpact(target.transform.position + Vector3.up * 1.2f, -forward, stats.Color);
            }
            else if (targetBuilding != null)
            {
                NetworkGameManager.Singleton?.ApplyBuildingDamage(OwnerClientId, targetBuilding.Id, 25);
            }

            PlayMeleeClientRpc(origin, _syncedYaw.Value);
        }

        [ServerRpc(RequireOwnership = true)]
        private void RequestRangedServerRpc(Vector3 origin, Vector3 direction)
        {
            if (IsDead || direction.sqrMagnitude < 0.01f)
            {
                return;
            }

            CharacterStats stats = GameRules.GetStats(Class);
            if (stats.RangedDamage <= 0 || Time.time - _serverLastRanged < stats.RangedCooldown)
            {
                return;
            }

            _serverLastRanged = Time.time;
            Vector3 validatedOrigin = _syncedPosition.Value + Vector3.up * 1.45f;
            if (Vector3.Distance(origin, validatedOrigin) > 6.5f)
            {
                origin = validatedOrigin;
            }

            direction = direction.normalized;
            Vector3 end = origin + direction * 100f;
            int hitType = 0;
            Color color = stats.Color;

            RaycastHit[] hits = Physics.RaycastAll(origin, direction, 100f, ~0);
            System.Array.Sort(hits, (left, right) => left.distance.CompareTo(right.distance));
            foreach (RaycastHit hit in hits)
            {
                NetworkPlayer target = hit.collider.GetComponentInParent<NetworkPlayer>();
                if (target == this)
                {
                    continue;
                }

                end = hit.point;
                if (target != null)
                {
                    if (!target.IsDead)
                    {
                        target.TakeDamage(this, stats.RangedDamage);
                        hitType = 1;
                        CombatEffects.SpawnImpact(hit.point, hit.normal, color, 1.2f);
                    }

                    break;
                }

                DestructibleBuilding building = hit.collider.GetComponentInParent<DestructibleBuilding>();
                if (building != null && !building.IsCollapsed)
                {
                    int buildingDamage = Class == CharacterClass.Cameraman ? 65 : 48;
                    NetworkGameManager.Singleton?.ApplyBuildingDamage(OwnerClientId, building.Id, buildingDamage);
                    hitType = 2;
                    CombatEffects.SpawnImpact(hit.point, hit.normal, new Color(0.95f, 0.66f, 0.28f), 1.35f);
                }
                else
                {
                    CombatEffects.SpawnImpact(hit.point, hit.normal, color, 0.75f);
                }

                break;
            }

            if (IsHost)
            {
                CombatEffects.SpawnTracer(origin, end, color, Class == CharacterClass.Speakerman ? 0.07f : 0.025f);
            }

            PlayShotClientRpc(origin, end, (int)Class, hitType);
        }

        private void TakeDamage(NetworkPlayer attacker, int damage)
        {
            if (!IsServer || IsDead)
            {
                return;
            }

            _health.Value = Mathf.Max(0, _health.Value - damage);
            if (_health.Value > 0)
            {
                return;
            }

            _deaths.Value += 1;
            _controller.enabled = false;
            if (attacker != null && attacker != this)
            {
                attacker._kills.Value += 1;
            }

            KillFeedClientRpc(
                attacker != null ? (int)attacker.Class : -1,
                (int)OwnerClientId,
                (int)Class);

            if (_respawnRoutine != null)
            {
                StopCoroutine(_respawnRoutine);
            }

            _respawnRoutine = StartCoroutine(RespawnRoutine());
        }

        private IEnumerator RespawnRoutine()
        {
            yield return new WaitForSeconds(GameRules.RespawnDelay);
            if (!IsSpawned)
            {
                yield break;
            }

            Vector3 spawn = CityGenerator.Instance != null
                ? CityGenerator.Instance.GetSpawnPoint((int)OwnerClientId + _deaths.Value)
                : new Vector3(0f, 0.40f, 0f);
            _controller.enabled = false;
            transform.position = spawn;
            transform.rotation = Quaternion.Euler(0f, Random.Range(-180f, 180f), 0f);
            _controller.enabled = true;
            _syncedPosition.Value = spawn;
            _syncedYaw.Value = transform.eulerAngles.y;
            _health.Value = GameRules.GetStats(Class).MaxHealth;
            _respawnRoutine = null;
        }

        [ClientRpc]
        private void PlayShotClientRpc(Vector3 origin, Vector3 end, int classId, int hitType)
        {
            CharacterClass characterClass = (CharacterClass)classId;
            Color color = GameRules.GetStats(characterClass).Color;
            CombatEffects.SpawnTracer(origin, end, color, characterClass == CharacterClass.Speakerman ? 0.07f : 0.025f);
        }

        [ClientRpc]
        private void PlayMeleeClientRpc(Vector3 origin, float yaw)
        {
            CombatEffects.SpawnMeleeArc(origin, Quaternion.Euler(0f, yaw, 0f), GameRules.GetStats(Class).Color);
        }

        [ClientRpc]
        private void KillFeedClientRpc(int killerClassId, int victimClientId, int victimClassId)
        {
            string killer = killerClassId >= 0 ? GetClassName((CharacterClass)killerClassId) : "Город";
            string victim = GetClassName((CharacterClass)victimClassId);
            GameEvents.ShowNotice($"{killer} вывел из строя {victim} (игрок {victimClientId})");
        }

        public static string GetClassName(CharacterClass characterClass)
        {
            switch (characterClass)
            {
                case CharacterClass.Toilet:
                    return "Туалет-танк";
                case CharacterClass.Speakerman:
                    return "Спикер-штурмовик";
                default:
                    return "Камера-стрелок";
            }
        }
    }
}
