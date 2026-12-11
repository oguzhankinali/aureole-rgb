using System.Buffers.Binary;
namespace Biostar.Core;
public static class LampPackets {
    public const int Size=51;
    private static void Check(Span<byte> p){if(p.Length!=Size)throw new ArgumentException("Expected 51 bytes");p.Clear();}
    public static void Auto(Span<byte> p,bool on){Check(p);p[0]=6;p[1]=(byte)(on?1:0);}
    public static void Range(Span<byte> p,int start,int end,Rgb c,bool commit){if(start<0||end<start||end>=220||!OutputColor.Allowed(c))throw new ArgumentException("Invalid range/color");Check(p);p[0]=5;p[1]=(byte)(commit?1:0);BinaryPrimitives.WriteUInt16LittleEndian(p.Slice(2,2),(ushort)start);BinaryPrimitives.WriteUInt16LittleEndian(p.Slice(4,2),(ushort)end);p[6]=c.R;p[7]=c.G;p[8]=c.B;p[9]=255;}
    // Intentionally only the previously tested 8-entry shape. Frame indexed by logical ID.
    public static void Multi(Span<byte> p,ReadOnlySpan<int> ids,ReadOnlySpan<Rgb> frame,bool commit){if(ids.Length!=8||frame.Length!=220)throw new ArgumentException("Invalid frame or packet size");Check(p);p[0]=4;p[1]=8;p[2]=(byte)(commit?1:0);for(int j=0;j<8;j++){int id=ids[j];if(id<0||id>=220)throw new ArgumentException("Invalid ID");var c=frame[id];if(!OutputColor.Allowed(c))throw new ArgumentException("RGB budget exceeded");BinaryPrimitives.WriteUInt16LittleEndian(p.Slice(3+j*2,2),(ushort)id);p[19+j*4]=c.R;p[20+j*4]=c.G;p[21+j*4]=c.B;p[22+j*4]=255;}}
}
