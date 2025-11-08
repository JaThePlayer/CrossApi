namespace CrossApi;


public interface IExportedInterface : IExported
{
}

public interface IExportedInterface<T> : IExportedInterface
    where T : IImported
{
    public static abstract T CreateInterfaceImportWrapper();
}

public interface IExported
{
}

public interface IImported
{
    public static abstract void ImportBindings(IImportCtx ctx, IExportData data);
    
    public IExported Underlying { get; set; }
}
