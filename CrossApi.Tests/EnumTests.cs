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

    [Fact]
    public void FlagEnums()
    {
        var ctx = new ApiCtx();
        ctx.RegisterType(typeof(ImportingMod));
        ctx.RegisterType(typeof(SourceMod));
        
        Assert.Equal(ImportingMod.FlagEnum.C, ImportingMod.AppendC(ImportingMod.FlagEnum.None));
        Assert.Equal(ImportingMod.FlagEnum.A | ImportingMod.FlagEnum.C, ImportingMod.AppendC(ImportingMod.FlagEnum.A));
        Assert.Equal(ImportingMod.FlagEnum.A | ImportingMod.FlagEnum.B | ImportingMod.FlagEnum.C, ImportingMod.AppendC(ImportingMod.FlagEnum.A | ImportingMod.FlagEnum.B));
    }
    
    [ModImport("SourceMod")]
    public partial class ImportingMod : IImported
    {
        public enum ApiEnum
        {
            Hello,
            World,
        }
        
        [Flags]
        public enum FlagEnum
        {
            None = 0,
            A = 1,
            B = 8, // mismatched on purpose
            C = 4,
        }


        public static partial ApiEnum InvertEnum(ApiEnum x);

        public static partial FlagEnum AppendC(FlagEnum flag);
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

        [Flags]
        public enum FlagEnum
        {
            None = 0,
            A = 1,
            B = 2,
            C = 4,
        }

        public static ApiEnum InvertEnum(ApiEnum x) => x switch
        {
            ApiEnum.Hello => ApiEnum.World,
            ApiEnum.World => ApiEnum.Hello,
            _ => throw new ArgumentOutOfRangeException(nameof(x), x, null)
        };
        
        public static FlagEnum AppendC(FlagEnum flag) => flag | FlagEnum.C;
    }
}