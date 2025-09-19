using System;
using System.Collections.Generic;
using System.Text;

namespace Vnc.Net.Std
{
    public class MonitorSnippet
    {
        public ushort X { get; set; }
        public ushort Y { get; set; }
        public ushort Width { get; set; }
        public ushort Height { get; set; }

        public MonitorSnippet(ushort x, ushort y, ushort width, ushort height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }
    }
}
