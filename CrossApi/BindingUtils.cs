using System.Collections;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace CrossApi;

internal static class BindingUtils
{
    [return: NotNullIfNotNull(nameof(o))]
    public static T? To<T>(object? o)
    {
        return (T?)To(o, typeof(T));
    }
    
    [return: NotNullIfNotNull(nameof(o))]
    public static object? To(object? o, Type targetType)
    {
        if (o == null)
            return null;

        if (o.GetType().IsAssignableTo(targetType))
            return o;

        if (o is IExported exported && targetType.IsAssignableTo(typeof(IImported)))
        {
            var newImported = (IImported)Activator.CreateInstance(targetType)!;
            newImported.Underlying = exported;
            return newImported;
        }

        if (o is IImported imported)
        {
            if (imported.Underlying.GetType().IsAssignableTo(targetType))
                return imported.Underlying;

            throw new StaleBindingException();
        }

        if (targetType.IsInterface && targetType.IsAssignableTo(typeof(IExportedInterface)))
        {
            var methods = targetType.GetMethods(Utils.StaticBindingFlags);
            foreach (var method in methods)
            {
                if (method.DeclaringType == targetType && method.Name.EndsWith(">.CreateInterfaceImportWrapper", StringComparison.Ordinal))
                {
                    var wrapper = (IImported)method.Invoke(null, null)!;
                    wrapper.Underlying = (IExported)o;
                    return wrapper;
                }
            }
        }

        // Allow binding collection interfaces
        if (o is IEnumerable enumerable && targetType.IsGenericType)
        {
            var targetGenericType = targetType.GetGenericTypeDefinition();
            if (targetGenericType == typeof(IEnumerable<>))
            {
                var destParams = targetType.GetGenericArguments();
                return Activator.CreateInstance(typeof(BindingEnumerable<>).MakeGenericType(destParams), enumerable)!;  
            }
            
            if (targetGenericType == typeof(IList<>) && FindInterfaceWithGenericTypeDefinition(o.GetType(), typeof(IList<>)) is {} iListType)
            {
                var dest = targetType.GetGenericArguments()[0];
                var src = iListType.GetGenericArguments()[0];
                
                return BindIListLike(o, src, dest);
            }
            
            if (targetGenericType == typeof(IReadOnlyList<>) && FindInterfaceWithGenericTypeDefinition(o.GetType(), typeof(IReadOnlyList<>)) is {} iReadOnlyListType)
            {
                var dest = targetType.GetGenericArguments()[0];
                var src = iReadOnlyListType.GetGenericArguments()[0];

                return BindIListLike(o, src, dest);
            }
        }

        if (targetType.IsEnum)
        {
            // Enums are marshaled by string.
            if (o.GetType().IsEnum)
            {
                if (Enum.TryParse(targetType, o.ToString(), out var enumValue)
                    && (targetType.GetCustomAttribute<FlagsAttribute>() is {} || targetType.IsEnumDefined(enumValue)))
                    return enumValue;
            }
            
            throw new UnbindableEnumException(targetType, o);
        }
        
        return o;
    }

    private static object BindIListLike(object o, Type src, Type dest)
    {
        // If we're sending a list back-and-forth, let's return the backing collection,
        // instead of creating a binding list of a binding list that just round-trips the objects around with lots of overhead.
        // TODO: If we received a BindingList<src, other>, then get the backing collection and create a BindingList<src, dest> over it.
        if (o is IBindingList bindingList)
        {
            if (o.GetType() == typeof(BindingList<,>).MakeGenericType(dest, src))
                return bindingList.SourceCollection;
        }
                
        return Activator.CreateInstance(typeof(BindingList<,>).MakeGenericType(src, dest), o)!;  
    }

    private static Type? FindInterfaceWithGenericTypeDefinition(Type inType, Type genericType)
    {
        foreach (var interfaceType in inType.GetInterfaces())
        {
            if (interfaceType.IsGenericType && interfaceType.GetGenericTypeDefinition() == genericType)
                return interfaceType;
        }

        return null;
    }
}

internal sealed class BindingEnumerable<T>(IEnumerable src) : IEnumerable<T>
{
    public IEnumerator<T> GetEnumerator() => src.Cast<object>().Select(BindingUtils.To<T>).GetEnumerator()!;

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}

internal interface IBindingList
{
    public object SourceCollection { get; }
}

internal sealed class BindingList<TSrc, TDest>(IList<TSrc> src) : IList<TDest>, IReadOnlyList<TDest>, IBindingList
{
    private static TSrc ToSrc(TDest dest) => BindingUtils.To<TSrc>(dest)!;
    private static TDest ToDest(TSrc dest) => BindingUtils.To<TDest>(dest)!;
    
    public IEnumerator<TDest> GetEnumerator() => src.Select(ToDest).GetEnumerator()!;

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    public void Add(TDest item)
    {
        src.Add(ToSrc(item));
    }

    public void Clear()
    {
        src.Clear();
    }

    public bool Contains(TDest item)
    {
        return src.Contains(ToSrc(item));
    }

    public void CopyTo(TDest[] array, int arrayIndex)
    {
        foreach (var obj in this)
        {
            array[arrayIndex++] = obj;
        }
    }

    public bool Remove(TDest item)
    {
        return src.Remove(ToSrc(item));
    }

    public int Count => src.Count;

    public bool IsReadOnly => src.IsReadOnly;
    
    public int IndexOf(TDest item)
    {
        return src.IndexOf(ToSrc(item));
    }

    public void Insert(int index, TDest item)
    {
        src.Insert(index, ToSrc(item));
    }

    public void RemoveAt(int index)
    {
        src.RemoveAt(index);
    }

    public TDest this[int index]
    {
        get => ToDest(src[index]);
        set => src[index] = ToSrc(value);
    }

    public object SourceCollection => src;
}

public sealed class StaleBindingException : Exception
{
    public override string Message => $"Attempt to use a binding to a stale binding.\nThis means a mod which Exports an Api has been hot-reloaded, but a different mod holds a reference to a binding made before the hot-reload and tries to use it.";
}

public sealed class UnbindableEnumException(Type targetType, object? obj) : Exception
{
    public override string Message => $"Cannot bind '{obj}' to enum '{targetType.Name}'.";
}