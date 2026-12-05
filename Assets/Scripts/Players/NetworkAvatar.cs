using UnityEngine;

namespace ToiletCity
{
    /// <summary>
    /// Builds original low-poly avatars from Unity primitives. This keeps the project
    /// self-contained and avoids shipping copyrighted third-party character assets.
    /// </summary>
    public sealed class NetworkAvatar : MonoBehaviour
    {
        private Transform _visualRoot;
        private Transform _headRoot;
        private Transform _leftLeg;
        private Transform _rightLeg;
        private Transform _leftArm;
        private Transform _rightArm;
        private CharacterClass _class;

        private static Material _ceramic;
        private static Material _dark;
        private static Material _skin;
        private static Material _lens;
        private static Material _yellow;
        private static Material _metal;

        private void Awake()
        {
            EnsureMaterials();
        }

        public void Build(CharacterClass characterClass)
        {
            _class = characterClass;
            _isDead = false;
            EnsureMaterials();

            if (_visualRoot != null)
            {
                Destroy(_visualRoot.gameObject);
            }

            _visualRoot = new GameObject("Visual").transform;
            _visualRoot.SetParent(transform, false);
            _headRoot = null;
            _leftLeg = _rightLeg = _leftArm = _rightArm = null;

            switch (characterClass)
            {
                case CharacterClass.Toilet:
                    BuildToilet();
                    break;
                case CharacterClass.Speakerman:
                    BuildSpeakerman();
                    break;
                default:
                    BuildCameraman();
                    break;
            }

            SetLayerRecursive(_visualRoot.gameObject, 2);
        }

        public void SetFirstPersonHidden(bool hidden)
        {
            if (_headRoot != null)
            {
                _headRoot.gameObject.SetActive(!hidden);
            }
        }

        public void SetDead(bool dead)
        {
            if (_visualRoot == null)
            {
                return;
            }

            _isDead = dead;
            _visualRoot.localRotation = dead ? Quaternion.Euler(0f, 0f, 82f) : Quaternion.identity;
            _visualRoot.localPosition = dead ? new Vector3(0f, 0.28f, 0f) : Vector3.zero;
        }

        public void Animate(float movementSpeed, float deltaTime)
        {
            if (_visualRoot == null || _isDead)
            {
                return;
            }

            float amount = Mathf.Clamp01(movementSpeed / 6f);
            float swing = Mathf.Sin(Time.time * 10f) * 32f * amount;
            float smoothing = 1f - Mathf.Exp(-14f * deltaTime);

            if (_leftLeg != null) _leftLeg.localRotation = Quaternion.Slerp(_leftLeg.localRotation, Quaternion.Euler(swing, 0f, 0f), smoothing);
            if (_rightLeg != null) _rightLeg.localRotation = Quaternion.Slerp(_rightLeg.localRotation, Quaternion.Euler(-swing, 0f, 0f), smoothing);
            if (_leftArm != null) _leftArm.localRotation = Quaternion.Slerp(_leftArm.localRotation, Quaternion.Euler(-swing * 0.65f, 0f, 0f), smoothing);
            if (_rightArm != null) _rightArm.localRotation = Quaternion.Slerp(_rightArm.localRotation, Quaternion.Euler(swing * 0.65f, 0f, 0f), smoothing);

            if (amount < 0.05f)
            {
                _visualRoot.localPosition = Vector3.Lerp(_visualRoot.localPosition, Vector3.zero, smoothing);
            }
            else
            {
                _visualRoot.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(Time.time * 10f)) * 0.055f * amount, 0f);
            }
        }

        private void BuildToilet()
        {
            _leftLeg = CreateLimb("LeftFoot", new Vector3(-0.25f, 0.14f, 0f), new Vector3(0.28f, 0.22f, 0.5f), _ceramic, 0.08f);
            _rightLeg = CreateLimb("RightFoot", new Vector3(0.25f, 0.14f, 0f), new Vector3(0.28f, 0.22f, 0.5f), _ceramic, -0.08f);

            PrimitiveFactory.CreateCylinder("Bowl", new Vector3(0f, 0.62f, 0f), 0.48f, 0.58f, _ceramic, _visualRoot);
            PrimitiveFactory.CreateCylinder("Seat", new Vector3(0f, 0.94f, 0f), 0.51f, 0.10f, _ceramic, _visualRoot);
            PrimitiveFactory.CreateCube("Tank", new Vector3(0f, 1.05f, -0.36f), new Vector3(0.82f, 0.78f, 0.30f), _ceramic, _visualRoot);
            PrimitiveFactory.CreateCube("FlushButton", new Vector3(0.22f, 1.46f, -0.36f), new Vector3(0.16f, 0.05f, 0.12f), _metal, _visualRoot);

            _headRoot = new GameObject("Head").transform;
            _headRoot.SetParent(_visualRoot, false);
            _headRoot.localPosition = new Vector3(0f, 1.42f, 0.06f);
            PrimitiveFactory.CreateSphere("Face", Vector3.zero, 0.27f, _skin, _headRoot);
            PrimitiveFactory.CreateSphere("EyeLeft", new Vector3(-0.10f, 0.05f, 0.23f), 0.035f, _dark, _headRoot);
            PrimitiveFactory.CreateSphere("EyeRight", new Vector3(0.10f, 0.05f, 0.23f), 0.035f, _dark, _headRoot);
            PrimitiveFactory.CreateCube("Mouth", new Vector3(0f, -0.10f, 0.25f), new Vector3(0.14f, 0.035f, 0.025f), _dark, _headRoot);

            _leftArm = CreateLimb("LeftArm", new Vector3(-0.53f, 0.92f, 0f), new Vector3(0.18f, 0.65f, 0.18f), _ceramic, 0.12f);
            _rightArm = CreateLimb("RightArm", new Vector3(0.53f, 0.92f, 0f), new Vector3(0.18f, 0.65f, 0.18f), _ceramic, -0.12f);
        }

        private void BuildCameraman()
        {
            Material uniform = PrimitiveFactory.CreateMaterial(new Color(0.12f, 0.28f, 0.42f), 0.15f);
            _leftLeg = CreateLimb("LeftLeg", new Vector3(-0.22f, 0.52f, 0f), new Vector3(0.27f, 0.95f, 0.30f), uniform, 0.03f);
            _rightLeg = CreateLimb("RightLeg", new Vector3(0.22f, 0.52f, 0f), new Vector3(0.27f, 0.95f, 0.30f), uniform, -0.03f);
            PrimitiveFactory.CreateCube("Torso", new Vector3(0f, 1.18f, 0f), new Vector3(0.78f, 0.82f, 0.45f), uniform, _visualRoot);
            PrimitiveFactory.CreateCube("Vest", new Vector3(0f, 1.18f, 0.25f), new Vector3(0.68f, 0.55f, 0.10f), _dark, _visualRoot);

            _leftArm = CreateLimb("LeftArm", new Vector3(-0.50f, 1.15f, 0f), new Vector3(0.20f, 0.78f, 0.22f), uniform, 0.08f);
            _rightArm = CreateLimb("RightArm", new Vector3(0.50f, 1.15f, 0f), new Vector3(0.20f, 0.78f, 0.22f), uniform, -0.08f);

            _headRoot = new GameObject("Head").transform;
            _headRoot.SetParent(_visualRoot, false);
            _headRoot.localPosition = new Vector3(0f, 1.80f, 0f);
            PrimitiveFactory.CreateCube("CameraBody", Vector3.zero, new Vector3(0.62f, 0.44f, 0.50f), _dark, _headRoot);
            GameObject lens = PrimitiveFactory.CreateCylinder("Lens", new Vector3(0f, 0f, 0.31f), 0.17f, 0.20f, _metal, _headRoot);
            lens.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            GameObject glass = PrimitiveFactory.CreateCylinder("LensGlass", new Vector3(0f, 0f, 0.42f), 0.125f, 0.025f, _lens, _headRoot);
            glass.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            PrimitiveFactory.CreateCube("RecordLight", new Vector3(0.22f, 0.13f, 0.26f), new Vector3(0.06f, 0.06f, 0.03f), _yellow, _headRoot);
        }

        private void BuildSpeakerman()
        {
            Material suit = PrimitiveFactory.CreateMaterial(new Color(0.72f, 0.53f, 0.08f), 0.12f);
            _leftLeg = CreateLimb("LeftLeg", new Vector3(-0.22f, 0.50f, 0f), new Vector3(0.28f, 0.90f, 0.30f), _dark, 0.02f);
            _rightLeg = CreateLimb("RightLeg", new Vector3(0.22f, 0.50f, 0f), new Vector3(0.28f, 0.90f, 0.30f), _dark, -0.02f);
            PrimitiveFactory.CreateCube("SpeakerTorso", new Vector3(0f, 1.20f, 0f), new Vector3(0.82f, 0.86f, 0.48f), _dark, _visualRoot);

            GameObject leftSpeaker = PrimitiveFactory.CreateCylinder("LeftSpeaker", new Vector3(-0.22f, 1.22f, 0.27f), 0.17f, 0.07f, _metal, _visualRoot);
            leftSpeaker.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            GameObject rightSpeaker = PrimitiveFactory.CreateCylinder("RightSpeaker", new Vector3(0.22f, 1.22f, 0.27f), 0.17f, 0.07f, _metal, _visualRoot);
            rightSpeaker.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            _leftArm = CreateLimb("LeftArm", new Vector3(-0.52f, 1.15f, 0f), new Vector3(0.21f, 0.80f, 0.22f), suit, 0.08f);
            _rightArm = CreateLimb("RightArm", new Vector3(0.52f, 1.15f, 0f), new Vector3(0.21f, 0.80f, 0.22f), suit, -0.08f);

            _headRoot = new GameObject("Head").transform;
            _headRoot.SetParent(_visualRoot, false);
            _headRoot.localPosition = new Vector3(0f, 1.82f, 0f);
            PrimitiveFactory.CreateCube("SpeakerHead", Vector3.zero, new Vector3(0.64f, 0.55f, 0.46f), suit, _headRoot);
            GameObject headSpeaker = PrimitiveFactory.CreateCylinder("HeadSpeaker", new Vector3(0f, 0f, 0.27f), 0.21f, 0.08f, _metal, _headRoot);
            headSpeaker.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            PrimitiveFactory.CreateCylinder("SpeakerCone", new Vector3(0f, 0f, 0.32f), 0.12f, 0.025f, _dark, _headRoot).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }

        private Transform CreateLimb(string name, Vector3 position, Vector3 scale, Material material, float zRotation)
        {
            Transform pivot = new GameObject(name).transform;
            pivot.SetParent(_visualRoot, false);
            pivot.localPosition = position;
            pivot.localRotation = Quaternion.Euler(0f, 0f, zRotation);
            PrimitiveFactory.CreateCube(name + "Mesh", new Vector3(0f, -scale.y * 0.22f, 0f), scale, material, pivot);
            return pivot;
        }

        private static void EnsureMaterials()
        {
            if (_ceramic != null)
            {
                return;
            }

            _ceramic = PrimitiveFactory.CreateMaterial(new Color(0.92f, 0.94f, 0.96f), 0.65f);
            _dark = PrimitiveFactory.CreateMaterial(new Color(0.06f, 0.07f, 0.09f), 0.25f);
            _skin = PrimitiveFactory.CreateMaterial(new Color(0.83f, 0.62f, 0.46f), 0.05f);
            _lens = PrimitiveFactory.CreateMaterial(new Color(0.04f, 0.20f, 0.32f), 0.95f);
            _yellow = PrimitiveFactory.CreateMaterial(new Color(1f, 0.28f, 0.05f), 0.25f);
            _metal = PrimitiveFactory.CreateMaterial(new Color(0.34f, 0.38f, 0.43f), 0.8f);
        }

        private static void SetLayerRecursive(GameObject target, int layer)
        {
            target.layer = layer;
            foreach (Transform child in target.transform)
            {
                SetLayerRecursive(child.gameObject, layer);
            }
        }
    }
}
