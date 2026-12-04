using UnityEngine;

namespace BountyHunter.Thieves
{
    // A row of arrowheads lying on the floor from one spot to another (in the vault's blackout, from
    // the diamond to a light switch), drawn over the dark so it shows the way. They light up one after
    // another toward the end, a short run lit at a time and the rest not shown at all, over and over,
    // so the light runs to the switch like a wave. Removes nothing by itself: its owner destroys it.
    public sealed class VaultSwitchArrow : MonoBehaviour
    {
        private const float Height = 0.08f;
        private const float HeadSize = 0.34f;
        private const float HeadGap = 0.42f;
        // How fast the light runs along (heads a second), how many are lit at once, how many dark
        // heads' time it waits at the end before starting again; an unlit head is not drawn.
        private const float HeadsPerSecond = 9f;
        private const float LitHeads = 3f;
        private const float PauseHeads = 3f;
        private const int Pixels = 32;
        private static Sprite head;

        private SpriteRenderer[] heads = new SpriteRenderer[0];
        private Color colour;

        // From start to end on the floor (only x and z count), in colour, at sortingOrder.
        public static VaultSwitchArrow Create(Transform parent, Vector3 start, Vector3 end, Color colour, int sortingOrder)
        {
            var root = new GameObject("Switch Arrow");
            root.transform.SetParent(parent, false);
            var arrow = root.AddComponent<VaultSwitchArrow>();
            arrow.colour = colour;

            var flatStart = new Vector3(start.x, Height, start.z);
            Vector3 way = new Vector3(end.x, Height, end.z) - flatStart;
            float length = way.magnitude;
            if (length < HeadGap) return arrow;

            Vector3 along = way / length;
            float angle = Mathf.Atan2(along.z, along.x) * Mathf.Rad2Deg;
            // Flat on the floor (sprite x along world x, sprite y along world z), turned to point along.
            Quaternion facing = Quaternion.Euler(90f, -angle, 0f);
            int count = Mathf.FloorToInt(length / HeadGap);
            arrow.heads = new SpriteRenderer[count];
            for (int i = 0; i < count; i++)
            {
                var piece = new GameObject("Head", typeof(SpriteRenderer));
                piece.transform.SetParent(root.transform, false);
                piece.transform.SetPositionAndRotation(flatStart + along * (HeadGap * (i + 0.5f)), facing);
                piece.transform.localScale = Vector3.one * HeadSize;
                var picture = piece.GetComponent<SpriteRenderer>();
                picture.sprite = Head();
                picture.sortingOrder = sortingOrder;
                arrow.heads[i] = picture;
            }

            arrow.Update();
            return arrow;
        }

        private void Update()
        {
            float front = Mathf.Repeat(Time.time * HeadsPerSecond, heads.Length + LitHeads + PauseHeads);
            for (int i = 0; i < heads.Length; i++)
            {
                // The head at the front is brightest, the ones just passed fade out behind it.
                float behind = front - i;
                float bright = behind >= 0f && behind < LitHeads ? 1f - behind / LitHeads : 0f;
                heads[i].enabled = bright > 0f;
                heads[i].color = new Color(colour.r, colour.g, colour.b, colour.a * bright);
            }
        }

        // A white arrowhead pointing right (+x), one unit across.
        private static Sprite Head()
        {
            if (head != null) return head;

            var texture = new Texture2D(Pixels, Pixels, TextureFormat.RGBA32, false) { name = "Switch Arrow Head" };
            var pixels = new Color32[Pixels * Pixels];
            for (int y = 0; y < Pixels; y++)
            {
                for (int x = 0; x < Pixels; x++)
                {
                    float u = (x + 0.5f) / Pixels;
                    float v = Mathf.Abs((y + 0.5f) / Pixels - 0.5f) * 2f;
                    // A chevron: inside the outer triangle, outside a smaller one set back from the tip.
                    bool inOuter = u <= 1f - v;
                    bool inInner = u <= 0.55f - v;
                    byte alpha = inOuter && !inInner ? (byte)255 : (byte)0;
                    pixels[y * Pixels + x] = new Color32(255, 255, 255, alpha);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            head = Sprite.Create(texture, new Rect(0f, 0f, Pixels, Pixels), new Vector2(0.5f, 0.5f), Pixels);
            return head;
        }
    }
}
