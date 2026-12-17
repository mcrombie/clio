using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace Clio.Desktop
{
    // The embedded illustration contains four rows of four sprites. Its pixels are only
    // cropped: no color replacement, background removal, or generated marks.
    // White-backed sheets retain their original pixels; the renderer can
    // apply the declared color key when compositing them onto map paper.
    // One owner keeps the decoded sprites for the lifetime of the renderer.
    internal sealed class GeneratedTerrainArt : IDisposable
    {
        private const int Columns = 4, Rows = 4;
        private const int GuideSize = 1254;
        // Guides follow the clear gutters in the generated outline atlas.
        private static readonly int[,] ColumnGuides = {
            { 0, 313, 627, 940, GuideSize },
            { 0, 313, 627, 940, GuideSize },
            { 0, 313, 627, 940, GuideSize },
            { 0, 313, 627, 940, GuideSize }
        };
        private static readonly int[] RowGuides = { 0, 340, 678, 946, GuideSize };
        internal const int WhiteMatteThreshold = 245;
        private readonly Bitmap[] sprites = new Bitmap[Columns * Rows];

        internal bool IsAvailable { get; private set; }
        internal bool UsesWhiteMatte { get; private set; }
        internal string LoadError { get; private set; }

        internal GeneratedTerrainArt()
        {
            using (Stream source = typeof(GeneratedTerrainArt).Assembly.GetManifestResourceStream("Clio.Terrain.atlas.png"))
            {
                if (source == null) return;
                try
                {
                    using (Bitmap atlas = new Bitmap(source))
                    {
                        if (atlas.Width < Columns || atlas.Height < Rows)
                        { Reject("The terrain atlas is smaller than its 4x4 grid."); return; }
                        Rectangle[] cells = new Rectangle[sprites.Length];
                        for (int i = 0; i < sprites.Length; i++)
                        {
                            int column = i % Columns, row = i / Columns;
                            cells[i] = Rectangle.FromLTRB(ColumnGuides[row, column] * atlas.Width / GuideSize,
                                RowGuides[row] * atlas.Height / GuideSize, ColumnGuides[row, column + 1] * atlas.Width / GuideSize,
                                RowGuides[row + 1] * atlas.Height / GuideSize);
                            bool whiteGutter;
                            if (!InspectGutter(atlas, cells[i], out whiteGutter))
                            {
                                Reject("Terrain atlas cell " + i + " has artwork or a non-white background in its gutter.");
                                return;
                            }
                            UsesWhiteMatte |= whiteGutter;
                        }
                        for (int i = 0; i < sprites.Length; i++)
                        {
                            sprites[i] = CropVisiblePixels(atlas, cells[i], UsesWhiteMatte);
                            if (sprites[i] == null)
                            {
                                Reject("Terrain atlas cell " + i + " contains no visible artwork.");
                                return;
                            }
                        }
                    }
                    IsAvailable = true;
                }
                catch (ArgumentException error) { Failed(error); }
                catch (ExternalException error) { Failed(error); }
                catch (IOException error) { Failed(error); }
                // GDI+ also reports an undecodable image as OutOfMemoryException.
                catch (OutOfMemoryException error) { Failed(error); }
            }
        }

        // Existing tree indices 0..7 are conifers, 8..15 broadleaf and
        // 16..23 autumn broadleaf. The neutral ink art serves both seasons.
        internal Bitmap Tree(int index)
        {
            return Sprite(index < 8 ? Wrap(index, 4) : 4 + Wrap(index - 8, 4));
        }

        internal Bitmap Mountain(int index) { return Sprite(8 + Wrap(index, 4)); }
        internal Bitmap Hill(int index) { return Sprite(12 + Wrap(index, 2)); }
        internal Bitmap Reed(int index) { return Sprite(14 + Wrap(index, 2)); }

        // Returned bitmaps belong to this object; callers draw but never
        // dispose, resize, or recolor them.
        internal Bitmap Sprite(int index)
        {
            return IsAvailable ? sprites[Wrap(index, sprites.Length)] : null;
        }

        private static int Wrap(int index, int count) { return (index % count + count) % count; }

        private void Failed(Exception error)
        {
            Reject("The generated terrain atlas could not be loaded: " + error.Message);
        }

        private void Reject(string message)
        {
            LoadError = message;
            Trace.TraceWarning(LoadError);
            Dispose();
        }

        private static bool IsWhite(byte[] row, int offset)
        {
            return row[offset] >= WhiteMatteThreshold && row[offset + 1] >= WhiteMatteThreshold &&
                row[offset + 2] >= WhiteMatteThreshold;
        }

        // A clear perimeter proves that adjacent illustrations do not cross
        // the cell boundary, and rejects flattened checkerboard backgrounds.
        private static bool InspectGutter(Bitmap atlas, Rectangle cell, out bool whiteGutter)
        {
            whiteGutter = false;
            BitmapData pixels = atlas.LockBits(cell, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                byte[] row = new byte[cell.Width * 4];
                for (int y = 0; y < cell.Height; y++)
                {
                    Marshal.Copy(IntPtr.Add(pixels.Scan0, y * pixels.Stride), row, 0, row.Length);
                    for (int x = 0; x < cell.Width; x++)
                    {
                        if (y > 0 && y < cell.Height - 1 && x > 0 && x < cell.Width - 1) continue;
                        int offset = x * 4;
                        if (row[offset + 3] == 0) continue;
                        if (!IsWhite(row, offset)) return false;
                        whiteGutter = true;
                    }
                }
                return true;
            }
            finally { atlas.UnlockBits(pixels); }
        }

        private static Bitmap CropVisiblePixels(Bitmap atlas, Rectangle cell, bool whiteMatte)
        {
            int left = cell.Width, top = cell.Height, right = -1, bottom = -1;
            BitmapData pixels = atlas.LockBits(cell, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                byte[] row = new byte[cell.Width * 4];
                for (int y = 0; y < cell.Height; y++)
                {
                    Marshal.Copy(IntPtr.Add(pixels.Scan0, y * pixels.Stride), row, 0, row.Length);
                    for (int x = 0; x < cell.Width; x++)
                    {
                        int offset = x * 4;
                        if (row[offset + 3] == 0 || whiteMatte && IsWhite(row, offset)) continue;
                        left = Math.Min(left, x); top = Math.Min(top, y);
                        right = Math.Max(right, x); bottom = Math.Max(bottom, y);
                    }
                }
            }
            finally { atlas.UnlockBits(pixels); }

            if (right < left || bottom < top) return null;
            // Retain a small background edge for interpolation at draw time.
            Rectangle crop = Rectangle.FromLTRB(cell.Left + Math.Max(0, left - 2),
                cell.Top + Math.Max(0, top - 2), cell.Left + Math.Min(cell.Width, right + 3),
                cell.Top + Math.Min(cell.Height, bottom + 3));
            return atlas.Clone(crop, PixelFormat.Format32bppArgb);
        }

        public void Dispose()
        {
            IsAvailable = false;
            UsesWhiteMatte = false;
            for (int i = 0; i < sprites.Length; i++)
            {
                if (sprites[i] != null) sprites[i].Dispose();
                sprites[i] = null;
            }
        }
    }
}
