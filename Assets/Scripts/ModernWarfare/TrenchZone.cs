using Core;
using UnityEngine;

namespace ModernWarfare
{
    /// <summary>
    /// Fortified trench dugout lane that grants -45% incoming explosive/artillery/drone blast damage
    /// to operators standing inside its perimeter.
    /// </summary>
    public sealed class TrenchZone : MonoBehaviour
    {
        public Vector2 HalfExtents { get; private set; } = new(3.5f, 1.4f);

        private Material _woodMat;
        private Material _parapetMat;

        public void Initialize(Vector3 worldPos, float yawDeg, float length = 7.0f, float width = 2.8f)
        {
            transform.position = new Vector3(worldPos.x, 0.006f, worldPos.z);
            transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            HalfExtents = new Vector2(length * 0.5f, width * 0.5f);

            BuildVisuals(length, width);
            ModernWarfareDirector.RegisterTrench(this);
        }

        private void BuildVisuals(float length, float width)
        {
            if (_woodMat != null) return;

            _woodMat = Palette.CreateLitMaterial("Mat_TrenchDuckboardRuntime", new Color(0.24f, 0.19f, 0.14f, 1f), 0.02f, 0.22f);
            _parapetMat = Palette.CreateLitMaterial("Mat_TrenchParapetRuntime", new Color(0.38f, 0.34f, 0.26f, 1f), 0.02f, 0.16f);

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "TrenchDuckboard";
            floor.transform.SetParent(transform, false);
            var fc = floor.GetComponent<Collider>();
            if (fc != null) Destroy(fc);
            floor.transform.localPosition = new Vector3(0f, 0.008f, 0f);
            floor.transform.localScale = new Vector3(length, 0.016f, width);
            var fmr = floor.GetComponent<MeshRenderer>();
            fmr.sharedMaterial = _woodMat;
            fmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            for (var side = -1; side <= 1; side += 2)
            {
                var lip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                lip.name = side < 0 ? "Parapet_N" : "Parapet_S";
                lip.transform.SetParent(transform, false);
                var lc = lip.GetComponent<Collider>();
                if (lc != null) Destroy(lc);
                lip.transform.localPosition = new Vector3(0f, 0.16f, side * (width * 0.5f + 0.14f));
                lip.transform.localScale = new Vector3(length + 0.3f, 0.30f, 0.28f);
                var lmr = lip.GetComponent<MeshRenderer>();
                lmr.sharedMaterial = _parapetMat;
                lmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        public bool ContainsPoint(Vector3 worldPos)
        {
            var local = transform.InverseTransformPoint(worldPos);
            return Mathf.Abs(local.x) <= HalfExtents.x && Mathf.Abs(local.z) <= HalfExtents.y;
        }

        private void OnDestroy()
        {
            ModernWarfareDirector.UnregisterTrench(this);
            if (_woodMat != null) Destroy(_woodMat);
            if (_parapetMat != null) Destroy(_parapetMat);
        }
    }
}
