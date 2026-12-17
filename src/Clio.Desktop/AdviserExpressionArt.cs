using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace Clio.Desktop
{
    // Each embedded texture is a 3x3 character sheet. Decode once into small
    // portraits; changing a report never reloads an atlas or changes game state.
    internal static class AdviserExpressionArt
    {
        private static readonly Dictionary<string, Bitmap[]> portraits = new Dictionary<string, Bitmap[]>(StringComparer.Ordinal);
        private static readonly object sync = new object();

        internal static Bitmap Portrait(string key, AdviserExpression expression)
        {
            if (!Enum.IsDefined(typeof(AdviserExpression), expression)) expression = AdviserExpression.Serious;
            lock (sync)
            {
                Bitmap[] sheet;
                if (!portraits.TryGetValue(key, out sheet))
                {
                    sheet = new Bitmap[9];
                    using (Stream stream = typeof(AdviserExpressionArt).Assembly.GetManifestResourceStream("Clio.Advisers.Expressions." + key + ".png"))
                    {
                        if (stream != null)
                        using (Image atlas = Image.FromStream(stream))
                        {
                            float cellWidth = atlas.Width / 3f, cellHeight = atlas.Height / 3f;
                            for (int i = 0; i < sheet.Length; i++)
                            {
                                Bitmap portrait = new Bitmap(320, 320, PixelFormat.Format32bppPArgb);
                                using (Graphics g = Graphics.FromImage(portrait))
                                {
                                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                                    using (ImageAttributes edges = new ImageAttributes())
                                    {
                                        edges.SetWrapMode(WrapMode.TileFlipXY);
                                        g.DrawImage(atlas, new Rectangle(0, 0, 320, 320), (i % 3) * cellWidth,
                                            (i / 3) * cellHeight, cellWidth, cellHeight, GraphicsUnit.Pixel, edges);
                                    }
                                }
                                sheet[i] = portrait;
                            }
                        }
                    }
                    portraits.Add(key, sheet);
                }
                return sheet[(int)expression];
            }
        }
    }
}
