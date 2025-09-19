using System;
using System.Collections.Generic;
using System.Text;

namespace Vnc.Net.Std
{
    public struct PixelFormat
    {
        public byte BitsPerPixel { get; set; }
        public byte Depth { get; set; }
        public byte BigEndianFlag { get; set; }
        public byte TrueColorFlag { get; set; }
        public ushort RedMax { get; set; }
        public ushort GreenMax { get; set; }
        public ushort BlueMax { get; set; }
        public byte RedShift { get; set; }
        public byte GreenShift { get; set; }
        public byte BlueShift { get; set; }

        public override string ToString()
        {
            return $"bpp={BitsPerPixel} depth={Depth} bigendian={BigEndianFlag} truecolor={TrueColorFlag} rmax={RedMax} gmax={GreenMax}" +
                $"bmax={BlueMax} rshift={RedShift} gshift={GreenShift} bshift={BlueShift}";
        }
    }
}
