namespace CrossApi.Tests;

public partial class EnumTests
{
    [Fact]
    public void EnumRoundTrip()
    {
        var ctx = new ApiCtx();
        ctx.RegisterType(typeof(ImportingMod));
        ctx.RegisterType(typeof(SourceMod));
        
        Assert.Equal(ImportingMod.ApiEnum.World, ImportingMod.InvertEnum(ImportingMod.ApiEnum.Hello));
        Assert.Equal(ImportingMod.ApiEnum.Hello, ImportingMod.InvertEnum(ImportingMod.ApiEnum.World));
        
        // Cannot convert ints to api enums.
        Assert.Throws<UnbindableEnumException>(() => ImportingMod.Bindings.InvertEnum.Invoke([0]));
        
        // Cannot convert missing enum values.
        Assert.Throws<UnbindableEnumException>(() => ImportingMod.InvertEnum((ImportingMod.ApiEnum)12));
    }
    
    [ModImport("SourceMod")]
    public partial class ImportingMod : IImported
    {
        public enum ApiEnum
        {
            Hello,
            World,
        }

        public static partial ApiEnum InvertEnum(ApiEnum x);
    }
    
    
    [ModExport("SourceMod")]
    public partial class SourceMod : IExported
    {
        // Different enum values and order, this must still work - enums are resolved via name.
        public enum ApiEnum
        {
            World = 4,
            Hello,
        }

        public static ApiEnum InvertEnum(ApiEnum x) => x switch
        {
            ApiEnum.Hello => ApiEnum.World,
            ApiEnum.World => ApiEnum.Hello,
            _ => throw new ArgumentOutOfRangeException(nameof(x), x, null)
        };
    }
}