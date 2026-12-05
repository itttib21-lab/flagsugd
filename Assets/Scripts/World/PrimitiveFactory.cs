using UnityEngine;

namespace ToiletCity
{
    public static class PrimitiveFactory
    {
        public static Material CreateMaterial(Color color, float smoothness = 0.25f)
        {
            var material = new Material(Shader.Find("Standard") ?? Shader.Find("Diffuse"));
            material.color = color;
            if (material.HasProperty("_Glossiness"))
            {
                material.SetFloat("_Glossiness", smoothness);
            }

            return material;
        }

        public static GameObject CreateCube(
            string name,
            Vector3 position,
            Vector3 scale,
            Material material,
            Transform parent = null,
            bool withCollider = false)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = position;
            cube.transform.localScale = scale;
            if (material != null)
            {
                cube.GetComponent<Renderer>().sharedMaterial = material;
            }

            if (!withCollider)
            {
                Object.Destroy(cube.GetComponent<Collider>());
            }

            return cube;
        }

        public static GameObject CreateCylinder(
            string name,
            Vector3 position,
            float radius,
            float height,
            Material material,
            Transform parent = null)
        {
            var cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cylinder.name = name;
            cylinder.transform.SetParent(parent, false);
            cylinder.transform.localPosition = position;
            // Unity's primitive cylinder is 2 units tall before scaling.
            cylinder.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            if (material != null)
            {
                cylinder.GetComponent<Renderer>().sharedMaterial = material;
            }

            Object.Destroy(cylinder.GetComponent<Collider>());
            return cylinder;
        }

        public static GameObject CreateSphere(
            string name,
            Vector3 position,
            float radius,
            Material material,
            Transform parent = null)
        {
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = name;
            sphere.transform.SetParent(parent, false);
            sphere.transform.localPosition = position;
            sphere.transform.localScale = Vector3.one * radius * 2f;
            if (material != null)
            {
                sphere.GetComponent<Renderer>().sharedMaterial = material;
            }

            Object.Destroy(sphere.GetComponent<Collider>());
            return sphere;
        }
    }
}
