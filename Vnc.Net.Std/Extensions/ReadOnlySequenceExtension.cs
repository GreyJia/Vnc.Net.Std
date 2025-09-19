using System;
using System.Buffers;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;

namespace Vnc.Net.Std
{
    public static class ReadOnlySequenceExtension
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ReadOnlySpan<byte> ForceGetReadOnlySpan(this ReadOnlySequence<byte> sequence, int offset, int length)
        {
            if (offset + length > sequence.Length)
                throw new InvalidOperationException();

            if (sequence.First.Length >= offset + length)
                return sequence.First.Span;

            var slice = sequence.Slice(offset, length);
            return slice.ToArray();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ReadOnlySpan<byte> ForceGetReadOnlySpan(this ReadOnlySequence<byte> sequence, int length)
        {
            return ForceGetReadOnlySpan(sequence, 0, length);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static byte ForceGet(this ReadOnlySequence<byte> seq, int index)
        {
            foreach (var segment in seq)
            {
                if (segment.Length > index)
                    return segment.Span[index];
                index -= segment.Length;
            }
            throw new InvalidOperationException();
        }
    }
}
