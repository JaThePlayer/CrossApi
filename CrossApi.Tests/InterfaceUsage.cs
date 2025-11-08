namespace CrossApi.Tests;

public class InterfaceUsage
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

        Assert.Equal(3, ImportingMod.Use.Invoke(add));

        var sub = ImportingMod.Create.Invoke();
        Assert.Equal(1, sub.Do(3, 2));
        
        Assert.Equal(3, ImportingMod.Count.Invoke([add, sub]));
    }

    [ModImport("SourceMod")]
    private static class ImportingMod
    {
        [ModImplementation("SourceMod.IMathOp")]
        public interface IMathOp : IExportedInterface<IMathOp.Imported>
        {
            int Do(int a, int b);
            
            // Would be generated:
            
            static Imported IExportedInterface<Imported>.CreateInterfaceImportWrapper()
            {
                return new Imported();
            }
            
            [ModImport("SourceMod.IMathOp")]
            public sealed class Imported : IMathOp, IImported
            {
                private static IFuncBinding<Imported, int, int, int> _do = null!;
            
                public int Do(int a, int b)
                {
                    return _do.Invoke(this, a, b);
                }

                static void IImported.ImportBindings(IImportCtx ctx, IExportData data)
                {
                    data.CreateFuncBinding(nameof(IMathOp.Do), ref _do);
                }

                public IExported Underlying { get; set; } = null!;
            }
        }

        public class AddOp : IMathOp
        {
            public int Do(int a, int b)
            {
                return a + b;
            }
        }
        
        public static IFuncBinding<IMathOp, int> Use = null!;
        public static IFuncBinding<IMathOp> Create = null!;
        public static IFuncBinding<IReadOnlyList<IMathOp>, int> Count = null!;
    }
    
    [ModExport("SourceMod")]
    private static class SourceMod
    {
        [ModExport("SourceMod.IMathOp")]
        public interface IMathOp : IExportedInterface<IMathOp.Imported>
        {
            public int Do(int a, int b);
            
            // Would be generated:
            
            static Imported IExportedInterface<Imported>.CreateInterfaceImportWrapper()
            {
                return new Imported();
            }
            
            [ModImport("SourceMod.IMathOp")]
            public sealed class Imported : IMathOp, IImported
            {
                private static IFuncBinding<Imported, int, int, int> _do = null!;
            
                public int Do(int a, int b)
                {
                    return _do.Invoke(this, a, b);
                }

                static void IImported.ImportBindings(IImportCtx ctx, IExportData data)
                {
                    data.CreateFuncBinding(nameof(IMathOp.Do), ref _do);
                }

                public IExported Underlying { get; set; } = null!;
            }
        }

        [ModExport("SourceMod.IDescription")]
        public interface IDescription : IExportedInterface<IDescription.Imported>
        {
            public string Description { get; }
            
            // Would be generated:
            
            static Imported IExportedInterface<Imported>.CreateInterfaceImportWrapper()
            {
                return new Imported();
            }
            
            [ModImport("SourceMod.IDescription")]
            public sealed class Imported : IDescription, IImported
            {
                private static IPropertyBinding<Imported, string> _description = null!;

                public string Description => _description.Get(this);

                static void IImported.ImportBindings(IImportCtx ctx, IExportData data)
                {
                    _description = data.CreatePropertyBinding<Imported, string>(nameof(IDescription.Description));
                }

                public IExported Underlying { get; set; } = null!;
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