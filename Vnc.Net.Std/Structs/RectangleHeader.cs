using System;
using System.Collections.Generic;
using System.Text;

namespace Vnc.Net.Std
{
    public struct RectangleHeader
    {
        public ushort X { get; set; }
        public ushort Y { get; set; }
        public ushort Width { get; set; }
        public ushort Height { get; set; }
        public VncEncoding Encoding { get; set; }

        public RectangleHeader(ushort x, ushort y, ushort width, ushort height, int encoding)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
            Encoding = (VncEncoding)encoding;
        }

        public override string ToString()
        {
            return $"[{X}, {Y}, {Width}, {Height}]";
        }
    }
}
