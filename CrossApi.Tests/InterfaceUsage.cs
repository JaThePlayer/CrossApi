namespace CrossApi.Tests;

public partial class InterfaceUsage
{
    [Fact]
    public void ImportingModCanImplementInterfaceFromSourceMod()
    {
        var ctx = new ApiCtx();
        ctx.RegisterType(typeof(SourceMod));
        ctx.RegisterType(typeof(SourceMod.IMathOp));
        ctx.RegisterType(typeof(SourceMod.IDescription));
        
        ctx.RegisterType(typeof(ImportingMod));
        ctx.RegisterType(typeof(ImportingMod.IMathOp));
        
        var add = new ImportingMod.AddOp();

        Assert.Equal(3, ImportingMod.Use(add));

        var sub = ImportingMod.Create();
        Assert.Equal(1, sub.Do(3, 2));
        
        Assert.Equal(3, ImportingMod.Count([add, sub]));
    }

    [ModImport("SourceMod")]
    private partial class ImportingMod : IImported
    {
        [ModImplementation("SourceMod.IMathOp")]
        public partial interface IMathOp : IExportedInterface<IMathOp.Imported>
        {
            int Do(int a, int b);
            
            // Would be generated:
            
            static Imported IExportedInterface<Imported>.CreateInterfaceImportWrapper()
            {
                return new Imported();
            }
            
            [ModImport("SourceMod.IMathOp")]
            public sealed partial class Imported : IMathOp, IImported
            {
                public partial int Do(int a, int b);
            }
        }

        public class AddOp : IMathOp
        {
            public int Do(int a, int b)
            {
                return a + b;
            }
        }

        public static partial int Use(IMathOp mathOp);

        public static partial IMathOp Create();

        public static partial int Count(IReadOnlyList<IMathOp> ops);
    }
    
    [ModExport("SourceMod")]
    private static partial class SourceMod
    {
        [ModExport("SourceMod.IMathOp")]
        public partial interface IMathOp : IExportedInterface<IMathOp.Imported>
        {
            public int Do(int a, int b);
            
            // Would be generated:
            
            static Imported IExportedInterface<Imported>.CreateInterfaceImportWrapper()
            {
                return new Imported();
            }
            
            [ModImport("SourceMod.IMathOp")]
            public sealed partial class Imported : IMathOp, IImported
            {
                public partial int Do(int a, int b);
            }
        }

        [ModExport("SourceMod.IDescription")]
        public partial interface IDescription : IExportedInterface<IDescription.Imported>
        {
            public string Description { get; }
            
            // Would be generated:
            
            static Imported IExportedInterface<Imported>.CreateInterfaceImportWrapper()
            {
                return new Imported();
            }
            
            [ModImport("SourceMod.IDescription")]
            public sealed partial class Imported : IDescription, IImported
            {
                public partial string Description { get; }
            }
        }
        
        public sealed class MinusOp : IMathOp, IDescription
        {
            public string Description => "Hi!";
            
            public int Do(int a, int b)
            {
                return a - b;
            }
        }
        
        public static int Use(IMathOp mathOp)
        {
            return mathOp.Do(1, 2);
        }

        public static IMathOp Create() => new MinusOp();

        public static int Count(IReadOnlyList<IMathOp> ops)
        {
            // 6 - (1+2) = 3
            Assert.IsType<IMathOp.Imported>(ops[0]);
            Assert.IsType<MinusOp>(ops[1]);
            return ops[1].Do(6, ops[0].Do(1, 2));
        }
    }
}