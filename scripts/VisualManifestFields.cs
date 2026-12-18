using System.Text.Json;
using System.Globalization;

namespace NewKOF;

// Store only the immutable values the renderer already consumes. Unrecognized or malformed
// entries keep the old cloned JsonElement and its exact deferred-validation behaviour.
internal static class ManifestScalar
{
    internal static bool Int(JsonElement e,string key,out int n)
    {
        n=0;
        return Field(e,key,out var value) && value.ValueKind==JsonValueKind.Number && value.TryGetInt32(out n);
    }
    internal static bool Field(JsonElement e,string key,out JsonElement v)
    {
        v=default;
        return e.ValueKind==JsonValueKind.Object && e.TryGetProperty(key,out v);
    }
}

internal readonly struct ManifestFrame
{
    private readonly JsonElement _raw;
    private readonly int _group,_image,_time,_x,_y,_index;
    // bit 0 typed; 1 null sprite; 2 even lexical -0; 3 horizontal; 4 vertical.
    private readonly byte _flags;
    private ManifestFrame(JsonElement raw)=>_raw=raw.Clone();
    private ManifestFrame(int g,int i,int t,int x,int y,int index,byte flags)
    { _group=g;_image=i;_time=t;_x=x;_y=y;_index=index;_flags=flags; }
    private bool T=> (_flags&1)!=0;
    private int RawInt(string key)=>_raw.GetProperty(key).GetInt32();
    public int Group=>T?_group:RawInt("group");
    public int Image=>T?_image:RawInt("image");
    public int Time=>T?_time:RawInt("time");
    public int X=>T?_x:RawInt("x");
    public int Y=>T?_y:RawInt("y");
    public int Index=>T?(_flags&2)==0?_index:throw new InvalidOperationException():RawInt("sprite_index");
    public JsonValueKind IndexKind=>T?(_flags&2)==0?JsonValueKind.Number:JsonValueKind.Null:_raw.GetProperty("sprite_index").ValueKind;
    public string IndexLabel=>T?(_flags&2)!=0?"":(_flags&4)!=0?"-0":_index.ToString(CultureInfo.InvariantCulture):_raw.GetProperty("sprite_index").ToString();
    public bool FlipH=>T?(_flags&8)!=0:(_raw.GetProperty("flip").GetString()??"").Contains('H');
    public bool FlipV=>T?(_flags&16)!=0:(_raw.GetProperty("flip").GetString()??"").Contains('V');
    internal JsonElement DiagnosticFallback=>_raw;

    public static ManifestFrame Read(JsonElement e)
    {
        if(!ManifestScalar.Int(e,"group",out int g)||!ManifestScalar.Int(e,"image",out int i)||
           !ManifestScalar.Int(e,"time",out int t)||!ManifestScalar.Int(e,"x",out int x)||!ManifestScalar.Int(e,"y",out int y)||
           !ManifestScalar.Field(e,"sprite_index",out var index)||!ManifestScalar.Field(e,"flip",out var flip)||
           flip.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))
            return new(e);
        int n=0; byte flags=1;
        if(index.ValueKind==JsonValueKind.Null) flags|=2;
        else if(index.ValueKind!=JsonValueKind.Number||!index.TryGetInt32(out n))return new(e);
        else if(n==0 && index.GetRawText()=="-0")flags|=4;
        string? s;
        try { s=flip.GetString(); }
        catch (Exception error) when (error is InvalidOperationException or JsonException or ArgumentException)
        {
            // JSON DOM may defer invalid surrogate/UTF-8 string decoding until GetString.
            // Do not make an optional malformed pose fail earlier, before the match binds.
            return new(e);
        }
        if(s is not null&&s.Contains('H'))flags|=8;
        if(s is not null&&s.Contains('V'))flags|=16;
        return new(g,i,t,x,y,n,flags);
    }
}

internal readonly struct ManifestSprite
{
    private readonly JsonElement _raw;
    private readonly int _ox,_oy,_page,_x,_y,_w,_h,_bx,_by,_bw,_bh;
    // zero is legacy, one typed/absent opaque bounds, two null, three object.
    private readonly byte _kind;
    private ManifestSprite(JsonElement raw)=>_raw=raw.Clone();
    private ManifestSprite(int ox,int oy,int page,int x,int y,int w,int h,int bx,int by,int bw,int bh,byte kind)
    { _ox=ox;_oy=oy;_page=page;_x=x;_y=y;_w=w;_h=h;_bx=bx;_by=by;_bw=bw;_bh=bh;_kind=kind; }
    private bool T=>_kind!=0;
    private int RawInt(string k)=>_raw.GetProperty(k).GetInt32();
    private int RawRegion(string k)=>_raw.GetProperty("region").GetProperty(k).GetInt32();
    private int RawBounds(string k)=>_raw.GetProperty("opaqueBounds").GetProperty(k).GetInt32();
    public int OriginX=>T?_ox:RawInt("origin_x");
    public int OriginY=>T?_oy:RawInt("origin_y");
    public int Page=>T?_page:RawRegion("page");
    public int X=>T?_x:RawRegion("x");
    public int Y=>T?_y:RawRegion("y");
    public int W=>T?_w:RawRegion("w");
    public int H=>T?_h:RawRegion("h");
    public int Bx=>T?_bx:RawBounds("x");
    public int By=>T?_by:RawBounds("y");
    public int Bw=>T?_bw:RawBounds("w");
    public int Bh=>T?_bh:RawBounds("h");
    public JsonValueKind BoundsKind=>_kind switch
    {
        1=>JsonValueKind.Undefined,2=>JsonValueKind.Null,3=>JsonValueKind.Object,
        _=>_raw.TryGetProperty("opaqueBounds",out var b)?b.ValueKind:JsonValueKind.Undefined
    };
    internal JsonElement DiagnosticFallback=>_raw;

    public static ManifestSprite Read(JsonElement e)
    {
        if(!ManifestScalar.Int(e,"origin_x",out int ox)||!ManifestScalar.Int(e,"origin_y",out int oy)||
           !ManifestScalar.Field(e,"region",out var r)||!ManifestScalar.Int(r,"page",out int p)||
           !ManifestScalar.Int(r,"x",out int x)||!ManifestScalar.Int(r,"y",out int y)||
           !ManifestScalar.Int(r,"w",out int w)||!ManifestScalar.Int(r,"h",out int h))
            return new(e);
        byte kind=1; int bx=0,by=0,bw=0,bh=0;
        if(ManifestScalar.Field(e,"opaqueBounds",out var b))
        {
            if(b.ValueKind==JsonValueKind.Null)kind=2;
            else if(ManifestScalar.Int(b,"x",out bx)&&ManifestScalar.Int(b,"y",out by)&&
                    ManifestScalar.Int(b,"w",out bw)&&ManifestScalar.Int(b,"h",out bh))kind=3;
            else return new(e);
        }
        return new(ox,oy,p,x,y,w,h,bx,by,bw,bh,kind);
    }
}
