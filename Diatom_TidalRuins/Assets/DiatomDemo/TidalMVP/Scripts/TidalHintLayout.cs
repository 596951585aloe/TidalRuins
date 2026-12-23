using UnityEngine;

namespace DiatomDemo.TidalMVP
{
    [System.Serializable]
    public sealed class TidalHintLayout
    {
        public bool showKeyLabels = true;
        [Header("Panel motion")]
        [Range(0,.6f)] public float enterSeconds = .22f;
        [Range(0,.6f)] public float exitSeconds = .14f;
        [Range(0,.1f)] public float scaleTravel = .04f;
        [Header("Placement")]
        public Vector2 globalAngles = new(-18,16);
        [Min(.1f)] public float enterRadius = 1.55f;
        [Min(0)] public float exitMargin = .25f;
        [Tooltip("World offsets from FieldHint_01, FieldHint_02, FieldHint_03 and the target rock.")]
        public Vector3 first = new(0,1.64f,.14f);
        public Vector3 second = new(-.68f,1.15f,0);
        public Vector3 attraction = new(.08f,1.52f,-.47f);
        public Vector3 rock = new(0,1.73f,.26f);
    }
}
