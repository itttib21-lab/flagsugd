using UnityEngine;

namespace ToiletCity
{
    public static class CombatEffects
    {
        private static Material _tracerMaterial;
        private static Material _impactMaterial;

        public static void SpawnTracer(Vector3 start, Vector3 end, Color color, float thickness = 0.025f)
        {
            if (Vector3.Distance(start, end) < 0.2f)
            {
                return;
            }

            if (_tracerMaterial == null)
            {
                _tracerMaterial = PrimitiveFactory.CreateMaterial(color, 0.1f);
                _tracerMaterial.EnableKeyword("_EMISSION");
            }

            _tracerMaterial.color = color;
            _tracerMaterial.SetColor("_EmissionColor", color * 1.5f);

            Vector3 direction = end - start;
            GameObject tracer = PrimitiveFactory.CreateCube(
                "Tracer",
                start + direction * 0.5f,
                new Vector3(thickness, thickness, direction.magnitude),
                _tracerMaterial);
            tracer.transform.rotation = Quaternion.LookRotation(direction);
            Object.Destroy(tracer, 0.075f);
        }

        public static void SpawnImpact(Vector3 position, Vector3 normal, Color color, float scale = 1f)
        {
            if (_impactMaterial == null)
            {
                _impactMaterial = PrimitiveFactory.CreateMaterial(color, 0.1f);
                _impactMaterial.EnableKeyword("_EMISSION");
            }

            _impactMaterial.color = color;
            _impactMaterial.SetColor("_EmissionColor", color);

            for (int i = 0; i < 5; i++)
            {
                Vector3 velocity = (normal * 2.5f + Random.insideUnitSphere * 2.2f) * scale;
                GameObject spark = PrimitiveFactory.CreateCube(
                    "ImpactSpark",
                    position,
                    Vector3.one * Random.Range(0.035f, 0.08f) * scale,
                    _impactMaterial);
                Rigidbody body = spark.AddComponent<Rigidbody>();
                body.velocity = velocity;
                body.useGravity = true;
                Object.Destroy(spark, 0.45f);
            }
        }

        public static void SpawnMeleeArc(Vector3 position, Quaternion rotation, Color color)
        {
            if (_tracerMaterial == null)
            {
                _tracerMaterial = PrimitiveFactory.CreateMaterial(color, 0.1f);
            }

            _tracerMaterial.color = color;
            GameObject arc = PrimitiveFactory.CreateCube(
                "MeleeArc",
                position + rotation * new Vector3(0f, 0f, 1.2f),
                new Vector3(1.5f, 0.12f, 0.18f),
                _tracerMaterial);
            arc.transform.rotation = rotation * Quaternion.Euler(0f, 35f, 25f);
            Object.Destroy(arc, 0.12f);
        }
    }
}
