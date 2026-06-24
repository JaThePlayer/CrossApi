# CrossApi

An experimental library to allow mods to provide API's that can be invoked by other mods without needing an assembly reference.

Mods can exchange classes, and even interface implementations between themselves.

## Usage

Here, we assume `SourceMod` is a mod providing an API, while `ImportingMod` is within in a different assembly,
without an assembly reference on `SourceMod`.

Authoring and importing an API is simple: (Note the `partial` usage in `ImportingMod.Person` - A source generator needs
to generate boilerplate to make everything work.)
```csharp
namespace SourceMod;

[ModExport("SourceMod.Person")]
public sealed class Person : IExported
{
    public static Person Create(string name) => new() { Name = name };
        
    public required string Name { get; init; }
    
    public int Points { get; set; }
    
    public void DoublePoints() 
    {
        Points *= 2;
    }
}

// Somewhere in SourceMod's initialization logic:
CrossApi.ApiCtx.Global.RegisterType(typeof(SourceMod.Person));
```

```csharp
namespace ImportingMod;

[ModImport("SourceMod.Person")]
public sealed partial class Person : IImported
{
    public partial static Person Create(string name);
    
    public partial string Name { get; }
    
    public partial int Points { get; set; }
    
    public partial void DoublePoints();
}

// Somewhere in ImportingMod's initialization logic:
CrossApi.ApiCtx.Global.RegisterType(typeof(ImportingMod.Person));
```

Importantly, it doesn't matter whether `SourceMod` or `ImportingMod` register their type first, 
as long as `SourceMod` registers its type before `ImportingMod` tries to actually use the imported methods.

Once everything is imported, making use of imported methods and types is seamless:
```csharp
// in ImportingMod:
var person = ImportingMod.Person.Create("Test");
Console.WriteLine(person.Name); // Test
person.Points += 20;
person.DoublePoints();
Console.WriteLine(person.Points); // 40
```

To check whether imported methods are available, you can make use of the `Bindings` class
generated in all classes implementing `IImported`:
```csharp
ImportingMod.Person.Bindings.Create.IsAvailable;
ImportingMod.Person.Bindings.Name.IsAvailable;
```

## Collection Marshalling

`IEnumerable<T>`, `IReadOnlyList<T>` and `IList<T>` types can be automatically marshalled between source and imported types.
(Wrapper types are created which perform the marshalling on access.)
```csharp
namespace SourceMod;

[ModExport("SourceMod.Person")]
public sealed class Person : IExported
{
    public static Person Create(string name) => new() { Name = name };
        
    public required string Name { get; init; }
    
    public static void PrintAll(IEnumerable<Person> people) 
    {
        foreach (var p in people)
            Console.WriteLine(p.Name);
    }
}
```

```csharp
namespace ImportingMod;

[ModImport("SourceMod.Person")]
public sealed partial class Person : IImported
{
    public partial static Person Create(string name);

    public partial static void PrintAll(IEnumerable<Person> people) 
    
    public partial string Name { get; }
}

ImportingMod.Person.PrintAll([
    ImportingMod.Person.Create("A"),
    ImportingMod.Person.Create("B")
]); // A \n B
```

## Exporting Interfaces

TODO: document