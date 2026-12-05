using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ToiletCity
{
    /// <summary>
    /// Local visual representation of an authoritative building. The server owns the
    /// health in NetworkGameManager; this component only renders damage and collapse.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class DestructibleBuilding : MonoBehaviour
    {
        private const float CollapseDuration = 1.15f;

        public int Id { get; private set; }
        public int Health { get; private set; }
        public bool IsCollapsed { get; private set; }

        private BoxCollider _collider;
        private Transform _structure;
        private Material _wallMaterial;
        private Color _originalColor;
        private Renderer[] _renderers;
        private Coroutine _collapseRoutine;

        public void Initialize(int id, Vector3 position, Vector3 size, int paletteIndex)
        {
            Id = id;
            Health = GameRules.MaximumBuildingHealth;
            name = $"Building_{id:000}";
            transform.position = position;
            transform.rotation = Quaternion.Euler(0f, ((paletteIndex % 5) - 2) * 2.5f, 0f);

            _collider = GetComponent<BoxCollider>();
            _collider.center = new Vector3(0f, size.y * 0.5f, 0f);
            _collider.size = size;
            _collider.isTrigger = false;

            Color[] palette =
            {
                new Color(0.58f, 0.62f, 0.68f),
                new Color(0.70f, 0.66f, 0.58f),
                new Color(0.49f, 0.57f, 0.62f),
                new Color(0.67f, 0.57f, 0.53f),
                new Color(0.54f, 0.61f, 0.52f)
            };

            _originalColor = palette[Mathf.Abs(paletteIndex) % palette.Length];
            _wallMaterial = PrimitiveFactory.CreateMaterial(Color.white, 0.12f);
            _wallMaterial.mainTexture = CreateFacadeTexture(_originalColor, paletteIndex);

            _structure = new GameObject("Structure").transform;
            _structure.SetParent(transform, false);

            PrimitiveFactory.CreateCube(
                "MainVolume",
                new Vector3(0f, size.y * 0.5f, 0f),
                size,
                _wallMaterial,
                _structure);

            // A slightly darker roof cap makes buildings readable from a distance.
            Material roofMaterial = PrimitiveFactory.CreateMaterial(_originalColor * 0.72f, 0.05f);
            PrimitiveFactory.CreateCube(
                "RoofCap",
                new Vector3(0f, size.y + 0.18f, 0f),
                new Vector3(size.x + 0.35f, 0.35f, size.z + 0.35f),
                roofMaterial,
                _structure);

            _renderers = GetComponentsInChildren<Renderer>();
        }

        private void Update()
        {
            NetworkGameManager manager = NetworkGameManager.Singleton;
            if (manager == null || Id < 0 || Id >= manager.BuildingStates.Count)
            {
                return;
            }

            int replicatedHealth = manager.BuildingStates[Id].Health;
            if (replicatedHealth != Health || (IsCollapsed && replicatedHealth > 0))
            {
                SetHealth(replicatedHealth);
            }
        }

        public void SetHealth(int health, bool immediate = false)
        {
            int clampedHealth = Mathf.Clamp(health, 0, GameRules.MaximumBuildingHealth);
            if (IsCollapsed && clampedHealth > 0)
            {
                RestoreBuilding();
            }

            if (IsCollapsed)
            {
                return;
            }

            Health = clampedHealth;
            float ratio = Health / (float)GameRules.MaximumBuildingHealth;

            if (_wallMaterial != null)
            {
                Color damageTint = Color.Lerp(new Color(0.38f, 0.38f, 0.38f), Color.white, ratio);
                _wallMaterial.color = damageTint;
                _wallMaterial.SetColor("_EmissionColor", Color.Lerp(new Color(0.3f, 0.08f, 0.02f), Color.black, ratio) * (1f - ratio) * 0.35f);
            }

            if (Health <= 0)
            {
                if (immediate)
                {
                    CollapseInstantly();
                }
                else if (_collapseRoutine == null)
                {
                    _collapseRoutine = StartCoroutine(CollapseRoutine());
                }
            }
        }

        private IEnumerator CollapseRoutine()
        {
            IsCollapsed = true;
            _collider.enabled = false;

            Material debrisMaterial = PrimitiveFactory.CreateMaterial(_originalColor * 0.8f, 0.02f);
            List<Rigidbody> debris = new List<Rigidbody>();

            for (int i = 0; i < 12; i++)
            {
                Vector3 offset = Random.insideUnitSphere * 3.5f;
                offset.y = Mathf.Abs(offset.y) * 0.5f + 0.4f;
                GameObject fragment = PrimitiveFactory.CreateCube(
                    "Debris",
                    transform.position + offset,
                    new Vector3(Random.Range(0.35f, 1.1f), Random.Range(0.3f, 0.8f), Random.Range(0.35f, 1.1f)),
                    debrisMaterial,
                    null,
                    true);
                Rigidbody body = fragment.AddComponent<Rigidbody>();
                body.mass = 2f;
                body.AddExplosionForce(7f, transform.position + Vector3.up, 8f, 0.8f, ForceMode.Impulse);
                debris.Add(body);
                Destroy(fragment, 7f);
            }

            float elapsed = 0f;
            Vector3 startPosition = _structure.localPosition;
            Quaternion startRotation = _structure.localRotation;
            Vector3 startScale = _structure.localScale;
            Vector3 endPosition = new Vector3(0f, -0.25f, 0f);
            Quaternion endRotation = Quaternion.Euler(3f, 0f, -4f);

            while (elapsed < CollapseDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / CollapseDuration));
                _structure.localPosition = Vector3.Lerp(startPosition, endPosition, t);
                _structure.localRotation = Quaternion.Slerp(startRotation, endRotation, t);
                _structure.localScale = new Vector3(
                    Mathf.Lerp(startScale.x, 1.06f, t),
                    Mathf.Lerp(startScale.y, 0.12f, t),
                    Mathf.Lerp(startScale.z, 1.06f, t));
                yield return null;
            }

            _structure.localScale = new Vector3(1.06f, 0.12f, 1.06f);
            _structure.localPosition = endPosition;
            _collapseRoutine = null;
        }

        private void RestoreBuilding()
        {
            if (_collapseRoutine != null)
            {
                StopCoroutine(_collapseRoutine);
                _collapseRoutine = null;
            }

            IsCollapsed = false;
            if (_collider != null)
            {
                _collider.enabled = true;
            }

            if (_structure != null)
            {
                _structure.localScale = Vector3.one;
                _structure.localPosition = Vector3.zero;
                _structure.localRotation = Quaternion.identity;
            }
        }

        private static Texture2D CreateFacadeTexture(Color wallColor, int seed)
        {
            const int width = 128;
            const int height = 256;
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[width * height];

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float noise = (((x * 31 + y * 17 + seed * 13) % 11) - 5) * 0.0025f;
                    Color color = wallColor + new Color(noise, noise, noise);
                    if (y % 32 == 0)
                    {
                        color *= 0.86f;
                    }

                    pixels[y * width + x] = color;
                }
            }

            for (int floor = 0; floor < 8; floor++)
            {
                for (int column = 0; column < 4; column++)
                {
                    int windowX = 10 + column * 30;
                    int windowY = 12 + floor * 30;
                    bool lit = ((floor * 7 + column * 3 + seed) % 9) == 0;
                    Color windowColor = lit
                        ? new Color(0.76f, 0.62f, 0.34f)
                        : new Color(0.075f, 0.15f, 0.22f);

                    for (int y = windowY; y < windowY + 16; y++)
                    {
                        for (int x = windowX; x < windowX + 18; x++)
                        {
                            bool frame = x == windowX || x == windowX + 17 || y == windowY || y == windowY + 15;
                            pixels[y * width + x] = frame ? wallColor * 0.55f : windowColor;
                        }
                    }
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            return texture;
        }

        private void CollapseInstantly()
        {
            IsCollapsed = true;
            if (_collider != null)
            {
                _collider.enabled = false;
            }

            if (_structure != null)
            {
                _structure.localScale = new Vector3(1.06f, 0.12f, 1.06f);
                _structure.localPosition = new Vector3(0f, -0.25f, 0f);
                _structure.localRotation = Quaternion.Euler(3f, 0f, -4f);
            }
        }
    }
}
