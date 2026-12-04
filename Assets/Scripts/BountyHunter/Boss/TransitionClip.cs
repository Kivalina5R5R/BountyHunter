using System;
using System.Collections;
using UnityEngine;

namespace BountyHunter.Thieves
{
    // A short film played over the wall with its background cut out, as sprite sheet pages (silent:
    // the boss's cutscenes play without sound)
    // in Assets/Resources/Transition (Tools/BossVideoArt/make_video_sheet.py): frames laid left to
    // right and top to bottom, page after page. The pages are big, so they are in memory only from
    // Load until Unload rather than with the scene.
    public sealed class TransitionClip
    {
        private const string Folder = "Transition/";
        private const int Columns = 2;
        private const int Rows = 6;
        private const float FramesPerSecond = 60f;

        // Its pages are named name_0, name_1, ...
        private readonly string name;
        private readonly int pages;
        private readonly int frames;
        // Stretches of frames (first to last, both kept out) skipped while playing, such as white flashes.
        private readonly (int First, int Last)[] cuts;

        private Texture2D[] loaded;
        // Moved on by every Load and Unload, so a load that was unloaded meanwhile knows to stop.
        private int loadTicket;
        private bool holdingQuiet;

        // How many clips are loading, and the background loading priority from before the first.
        private static int quietHolders;
        private static ThreadPriority priorityBeforeQuiet;

        // cuts: stretches of frames to skip while playing, each from its first to its last frame.
        public TransitionClip(string name, int pages, int frames, params (int First, int Last)[] cuts)
        {
            this.name = name;
            this.pages = pages;
            this.frames = frames;
            this.cuts = cuts ?? Array.Empty<(int, int)>();
        }

        public float Seconds => frames / FramesPerSecond;

        // True once every page is in memory.
        public bool IsLoaded { get; private set; }

        // True from the start of Load until it has finished or failed.
        public bool IsLoading { get; private set; }

        // One frame's width against its height.
        public float Aspect => IsLoaded ? loaded[0].width * Rows / (float)(loaded[0].height * Columns) : 1f;

        // Loads the pages without holding up the game: one page at a time, with background loading
        // turned down while any clip loads, so a page is never more than a little work on a frame. A
        // missing page is logged and leaves it unloaded, so the caller goes without the film. Unload
        // while it runs stops it, and the pages it had are let go.
        public IEnumerator Load()
        {
            if (IsLoaded || IsLoading) yield break;

            IsLoading = true;
            int ticket = ++loadTicket;
            HoldQuietLoading();
            var textures = new Texture2D[pages];
            for (int i = 0; i < pages; i++)
            {
                ResourceRequest page = Resources.LoadAsync<Texture2D>($"{Folder}{name}_{i}");
                yield return page;
                textures[i] = page.asset as Texture2D;
                if (ticket != loadTicket)
                {
                    Release(textures);
                    yield break;
                }

                if (textures[i] == null)
                {
                    Debug.LogError($"[TransitionClip] Page {i} of {name} is missing");
                    Release(textures);
                    IsLoading = false;
                    ReleaseQuietLoading();
                    yield break;
                }

                // A frame between pages, so their last bits of work do not pile onto one frame.
                yield return null;
            }

            loaded = textures;
            IsLoaded = true;
            IsLoading = false;
            ReleaseQuietLoading();
        }

        public void Unload()
        {
            loadTicket++;
            IsLoaded = false;
            IsLoading = false;
            ReleaseQuietLoading();
            Release(loaded);
            loaded = null;
        }

        private static void Release(Texture2D[] textures)
        {
            if (textures == null) return;
            foreach (Texture2D page in textures)
            {
                if (page != null) Resources.UnloadAsset(page);
            }
        }

        // The pages are huge (tens of MB each), so while any clip loads, Unity's background loading
        // runs at low priority: less of each frame goes to it, and the game keeps its frame rate.
        private void HoldQuietLoading()
        {
            if (holdingQuiet) return;
            holdingQuiet = true;
            if (quietHolders++ == 0)
            {
                priorityBeforeQuiet = Application.backgroundLoadingPriority;
                Application.backgroundLoadingPriority = ThreadPriority.Low;
            }
        }

        private void ReleaseQuietLoading()
        {
            if (!holdingQuiet) return;
            holdingQuiet = false;
            if (--quietHolders == 0) Application.backgroundLoadingPriority = priorityBeforeQuiet;
        }

        // seconds moved on past any cut it falls in (unchanged when it is in none).
        public float SkipCuts(float seconds)
        {
            int frame = Mathf.FloorToInt(seconds * FramesPerSecond);
            foreach ((int first, int last) in cuts)
            {
                if (frame >= first && frame <= last) return (last + 1) / FramesPerSecond;
            }

            return seconds;
        }

        // The page holding the frame (past the end, the last frame), and where on it the frame is. The
        // area stops half a pixel short of each edge, so the filter does not pick up the next frame.
        public Texture2D FrameAt(float seconds, out Rect area)
        {
            int frame = Mathf.Clamp(Mathf.FloorToInt(seconds * FramesPerSecond), 0, frames - 1);
            int perPage = Columns * Rows;
            Texture2D page = loaded[Mathf.Min(frame / perPage, loaded.Length - 1)];
            int inPage = frame % perPage;
            float width = 1f / Columns;
            float height = 1f / Rows;
            float insetX = 0.5f / page.width;
            float insetY = 0.5f / page.height;
            area = new Rect(inPage % Columns * width + insetX, 1f - (inPage / Columns + 1) * height + insetY, width - insetX * 2f, height - insetY * 2f);
            return page;
        }
    }
}
