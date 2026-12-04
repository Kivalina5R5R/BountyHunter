using UnityEngine;

namespace BountyHunter.Thieves
{
    // The shadow the hovering helicopter casts on the rooftop (boss phase 2): where it falls is where
    // the boss climbs aboard. Its picture (a soft stand-in is drawn here until one is set) lies on the
    // floor, swaying a little as a hovering helicopter does, with the climb ring round it filling as
    // the boss climbs (the vault's steal ring). GlideTo sends it across the floor to a new spot (the
    // helicopter flying over, not a jump); FlyAway takes it off the floor towards the wall (the boss got
    // away).
    public sealed class HelicopterShadow : MonoBehaviour
    {
        private const float Height = 0.04f;
        // Under the characters (players 20, the boss 10), over the floor's hiding spots.
        private const int ShadowOrder = 6;
        private const int RingOrder = 7;
        private const float FadeInSeconds = 0.5f;
        private const float FlyAwaySeconds = 1.2f;
        private const float FlyAwayReach = 4f;
        // The hover's sway: how far (metres) and how much it turns (degrees), and how slowly.
        private const float SwayReach = 0.06f;
        private const float SwayDegrees = 4f;
        private const float SwaySeconds = 2.6f;
        private static readonly int FillId = Shader.PropertyToID("_Fill");
        private static Sprite standIn;

        private SpriteRenderer picture;
        private SpriteRenderer climbRing;
        private MaterialPropertyBlock block;
        private Color shade;
        private float speed;
        private Vector3 from;
        private Vector3 to;
        private float glideStartedAt;
        private float glideSeconds;
        private float shownAt;
        private float flownAt = float.MaxValue;

        // Where the shadow is now (it moves while gliding).
        public Vector3 Position => new Vector3(transform.position.x, 0f, transform.position.z);

        // Still gliding to its new spot.
        public bool Gliding => Time.time < glideStartedAt + glideSeconds;

        // shadow may be null for the stand-in, width metres across, drawn in shade; it glides at
        // speed metres a second. The climb ring (ring, drawn with radialFill in climbColour) reaches
        // a little past climbRadius.
        public static HelicopterShadow Create(Transform parent, Sprite shadow, float width, Color shade, float speed, float climbRadius, Sprite ring,
            Material radialFill, Color climbColour)
        {
            var root = new GameObject("Helicopter Shadow");
            root.transform.SetParent(parent, false);
            var cast = root.AddComponent<HelicopterShadow>();
            cast.block = new MaterialPropertyBlock();
            cast.shade = shade;
            cast.speed = Mathf.Max(0.1f, speed);
            Sprite look = shadow != null ? shadow : StandIn();
            cast.picture = Part(root.transform, "Shadow", look, ShadowOrder);
            cast.picture.transform.localScale = Vector3.one * (width / Mathf.Max(0.0001f, look.bounds.size.x));
            if (ring != null)
            {
                cast.climbRing = Part(root.transform, "Climb Ring", ring, RingOrder);
                if (radialFill != null) cast.climbRing.sharedMaterial = radialFill;
                cast.climbRing.color = climbColour;
                cast.climbRing.transform.localScale = Vector3.one * ((climbRadius * 2f + 0.5f) / Mathf.Max(0.0001f, ring.bounds.size.x));
            }

            cast.ShowClimb(0f);
            return cast;
        }

        // Falls on spot at once, fading in (the helicopter arriving).
        public void PlaceAt(Vector3 spot)
        {
            from = to = new Vector3(spot.x, Height, spot.z);
            glideSeconds = 0f;
            shownAt = Time.time;
            flownAt = float.MaxValue;
            transform.SetPositionAndRotation(to, Quaternion.Euler(90f, 0f, 0f));
        }

        // Glides across the floor to spot.
        public void GlideTo(Vector3 spot)
        {
            from = transform.position;
            to = new Vector3(spot.x, Height, spot.z);
            glideStartedAt = Time.time;
            glideSeconds = Vector3.Distance(from, to) / speed;
            ShowClimb(0f);
        }

        // How far up the boss has got (0 to 1).
        public void ShowClimb(float climbed)
        {
            if (climbRing == null) return;

            climbRing.enabled = climbed > 0f && Time.time < flownAt;
            climbRing.GetPropertyBlock(block);
            block.SetFloat(FillId, Mathf.Clamp01(climbed));
            climbRing.SetPropertyBlock(block);
        }

        // The helicopter flies off, the boss aboard: the shadow slides off towards the wall and fades.
        public void FlyAway()
        {
            flownAt = Time.time;
            from = transform.position;
            if (climbRing != null) climbRing.enabled = false;
        }

        private void Update()
        {
            float alpha = Mathf.Clamp01((Time.time - shownAt) / FadeInSeconds);
            Vector3 at = Gliding ? Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, (Time.time - glideStartedAt) / glideSeconds)) : to;
            if (Time.time >= flownAt)
            {
                float flown = Mathf.Clamp01((Time.time - flownAt) / FlyAwaySeconds);
                at = from + Vector3.forward * (FlyAwayReach * flown * flown);
                alpha *= 1f - flown;
            }

            transform.position = at;
            float sway = Mathf.Sin(Time.time * Mathf.PI * 2f / SwaySeconds);
            picture.transform.localPosition = new Vector3(SwayReach * sway, SwayReach * 0.5f * Mathf.Cos(Time.time * Mathf.PI * 2f / SwaySeconds), 0f);
            picture.transform.localRotation = Quaternion.Euler(0f, 0f, SwayDegrees * sway);
            picture.color = new Color(shade.r, shade.g, shade.b, shade.a * alpha);
        }

        private static SpriteRenderer Part(Transform parent, string name, Sprite sprite, int order)
        {
            var piece = new GameObject(name, typeof(SpriteRenderer));
            piece.transform.SetParent(parent, false);
            var part = piece.GetComponent<SpriteRenderer>();
            part.sprite = sprite;
            part.sortingOrder = order;
            return part;
        }

        // Until the real picture is set: a soft dark oval, wider than long.
        private static Sprite StandIn()
        {
            if (standIn != null) return standIn;

            const int width = 96;
            const int height = 64;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { name = "Helicopter Shadow Stand-in" };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / width * 2f - 1f;
                    float v = (y + 0.5f) / height * 2f - 1f;
                    float edge = Mathf.Clamp01((1f - Mathf.Sqrt(u * u + v * v)) * 4f);
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)(255 * edge));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            standIn = Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), width);
            return standIn;
        }
    }
}
