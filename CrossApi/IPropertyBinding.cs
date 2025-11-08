using System.Reflection;
using System.Runtime.CompilerServices;

namespace CrossApi;

public interface IPropertyBindable
{
    public IPropertyBinding<TSrc, TProp> CreateBinding<TSrc, TProp>() where TSrc : IImported;
}

public interface IPropertyBinding<in TSrc, TProp> where TSrc : IImported
{
    /// <summary>
    /// Whether this property has been exposed by any api yet.
    /// </summary>
    public bool IsAvailable { get; }
    
    /// <summary>
    /// Whether this property has an exposed getter.
    /// </summary>
    public bool HasGetter { get; }
    
    /// <summary>
    /// Whether this property has an exposed setter.
    /// </summary>
    public bool HasSetter { get; }
    
    /// <summary>
    /// Gets the value of this property.
    /// </summary>
    /// <param name="obj">The object to read the property on.</param>
    /// <returns>The value of the property.</returns>
    /// <exception cref="PropertyNotExportedException">The property has not been exported by any mod yet.</exception>
    /// <exception cref="PropertyGetterNotExportedException">The property does not have an exported getter yet.</exception>
    public TProp Get(TSrc obj);
    
    /// <summary>
    /// Sets the value of this property.
    /// </summary>
    /// <param name="obj">The object to read the property on.</param>
    /// <param name="value">The value to set the property to.</param>
    /// <exception cref="PropertyNotExportedException">The property has not been exported by any mod yet.</exception>
    /// <exception cref="PropertySetterNotExportedException">The property does not have an exported setter yet.</exception>
    public void Set(TSrc obj, TProp value);
}

internal sealed class UnknownPropertyBindable(string typeApiName, string propName) : IPropertyBindable
{
    internal readonly string TypeApiName = typeApiName;
    internal readonly string PropertyName = propName;
    
    internal Type? DeclaringType;
    internal Type? PropertyType;
    internal Func<object, object>? Getter;
    internal MethodInvoker? Setter;
    
    public IPropertyBinding<TSrc, TProp> CreateBinding<TSrc, TProp>() where TSrc : IImported
    {
        return new UnknownPropertyBinding<TSrc, TProp>(this);
    }

    public void SetProperty(PropertyInfo info)
    {
        DeclaringType = info.DeclaringType!;
        PropertyType = info.PropertyType;
        Getter = info.GetMethod is { IsPublic: true } ? self => info.GetValue(BindingUtils.To(self, DeclaringType))! : null;
        Setter = info.SetMethod is { IsPublic: true } setter && !info.IsInitOnly() ? MethodInvoker.Create(setter) : null;
    }
    
    public void SetProperty<TDecl, TProp>(Func<TDecl, TProp> getter)
    {
        DeclaringType = typeof(TDecl);
        PropertyType = typeof(TProp);
        Getter = self => getter(BindingUtils.To<TDecl>(self))!;
        Setter = null;
    }
    
    class UnknownPropertyBinding<TSrc, TProp>(UnknownPropertyBindable bindable) : IPropertyBinding<TSrc, TProp>
        where TSrc : IImported
    {
        public bool IsAvailable => bindable.DeclaringType is not null;
        public bool HasGetter => bindable.Getter is not null;
        public bool HasSetter => bindable.Setter is not null;

        public TProp Get(TSrc obj)
        {
            if (bindable.DeclaringType is null)
                throw new PropertyNotExportedException(bindable.TypeApiName, bindable.PropertyName);
            if (bindable.Getter is null)
                throw new PropertyGetterNotExportedException(bindable.TypeApiName, bindable.PropertyName);

            return BindingUtils.To<TProp>(bindable.Getter(obj));
        }

        public void Set(TSrc obj, TProp value)
        {
            if (bindable.DeclaringType is null || bindable.PropertyType is null)
                throw new PropertyNotExportedException(bindable.TypeApiName, bindable.PropertyName);
            if (bindable.Setter is null)
                throw new PropertySetterNotExportedException(bindable.TypeApiName, bindable.PropertyName);
            
            bindable.Setter.Invoke(BindingUtils.To(obj, bindable.DeclaringType), BindingUtils.To(value, bindable.PropertyType));
        }
    }
}

public sealed class PropertyNotExportedException(string typeName, string name) : Exception
{
    public override string Message => $"Api Property '{typeName}.{name}' is not exported!";
}

public sealed class PropertyGetterNotExportedException(string typeName, string name) : Exception
{
    public override string Message => $"Api Property '{typeName}.{name}' does not have an exported getter!";
}

public sealed class PropertySetterNotExportedException(string typeName, string name) : Exception
{
    public override string Message => $"Api Property '{typeName}.{name}' does not have an exported setter!";
}
