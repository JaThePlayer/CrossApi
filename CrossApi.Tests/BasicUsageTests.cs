using System.Collections;

namespace CrossApi.Tests;

public partial class BasicUsageTests
{
    private void SourceModInit(ApiCtx apiCtx)
    {
        apiCtx.RegisterType(typeof(SourceMod.Person));
        apiCtx.RegisterType(typeof(SourceMod.Exports));
    }
    
    private void SourceModInitV2(ApiCtx apiCtx)
    {
        apiCtx.RegisterType(typeof(SourceModV2.Person));
        apiCtx.RegisterType(typeof(SourceModV2.Exports));
    }
    
    private static void ImportingModInit(ApiCtx apiCtx)
    {
        apiCtx.RegisterType(typeof(ImportingMod.Imports));
        apiCtx.RegisterType(typeof(ImportingMod.Person));
    }

    private void ShouldBeReady()
    {
        Assert.True(ImportingMod.Imports.Bindings.CreatePerson.IsAvailable);
        var person = ImportingMod.Imports.CreatePerson("John Doe");
        Assert.Equal("John Doe", person.Name);
        
        // Method calls work:
        Assert.Equal("john doe", person.NameLower());
        
        Assert.Equal(0, person.Money);
        person.Money += 20;
        Assert.Equal(20, person.Money);
        person.Money += 20;
        Assert.Equal(40, person.Money);
    }
    
    [Fact]
    public void FirstExportThenImport()
    {
        var apiCtx = new ApiCtx();
        SourceModInit(apiCtx);
        ImportingModInit(apiCtx);
        ShouldBeReady();
    }

    [Fact]
    public void FirstImportThenExport()
    {
        var apiCtx = new ApiCtx();
        ImportingModInit(apiCtx);
        Assert.False(ImportingMod.Imports.Bindings.CreatePerson.IsAvailable);
        SourceModInit(apiCtx);
        ShouldBeReady();
    }

    [Fact]
    public void HotReloading()
    {
        var apiCtx = new ApiCtx();
        ImportingModInit(apiCtx);
        
        Assert.False(ImportingMod.Imports.Bindings.CreatePerson.IsAvailable);
        
        SourceModInit(apiCtx);
        
        Assert.True(ImportingMod.Imports.Bindings.CreatePerson.IsAvailable);
        var person = ImportingMod.Imports.CreatePerson("John Doe");
        Assert.Equal("John Doe", person.Name);
        
        SourceModInitV2(apiCtx);
        Assert.Throws<StaleBindingException>(() => person.Name);
        
        var personB = ImportingMod.Imports.CreatePerson("John Doe");
        Assert.Equal("John Doe V2", personB.Name);
    }

    [Fact]
    public void AppropriateExceptionsThrownOnMissingExports()
    {
        var apiCtx = new ApiCtx();
        ImportingModInit(apiCtx);
        
        Assert.False(ImportingMod.Imports.Bindings.CreatePerson.IsAvailable);
        Assert.Throws<MissingApiMethodException>(() => ImportingMod.Imports.CreatePerson(null!));
        
        // Only export api methods, but not api types:
        apiCtx.RegisterType(typeof(SourceMod.Exports));
        Assert.True(ImportingMod.Imports.Bindings.CreatePerson.IsAvailable);
        
        var person = ImportingMod.Imports.Bindings.CreatePerson.Invoke("John Doe");
        Assert.Throws<PropertyNotExportedException>(() => person.Name);
        Assert.Throws<PropertyNotExportedException>(() => person.Name = "test");
    }
    
    [Fact]
    public void AppropriateExceptionThrownOnSettingReadOnlyProp()
    {
        var apiCtx = new ApiCtx();
        SourceModInit(apiCtx);
        ImportingModInit(apiCtx);
        
        var person = ImportingMod.Imports.CreatePerson("John Doe");
        // Init-only props are treated as not having an exported setter.
        Assert.Throws<PropertySetterNotExportedException>(() => person.Name = "Other");
    }

    [Fact]
    public void IEnumerableIsMarshalled()
    {
        var apiCtx = new ApiCtx();
        SourceModInit(apiCtx);
        ImportingModInit(apiCtx);
        
        Assert.True(ImportingMod.Imports.Bindings.EnumeratePeople.IsAvailable);
        string[] names = ["A", "B"];
        AssertHasPeopleNamed(names, ImportingMod.Imports.EnumeratePeople(["A", "B"]));

        // ... even when nested
        var groups = ImportingMod.Imports.EnumeratePeopleGroups(["A", "B"]);
        // multiple enumeration should also work
        // ReSharper disable once PossibleMultipleEnumeration
        Assert.Equal(3, groups.Count());
        // ReSharper disable once PossibleMultipleEnumeration
        foreach (var gr in groups)
            AssertHasPeopleNamed(names, gr);
    }

    [Fact]
    public void IListIsMarshalled()
    {
        var apiCtx = new ApiCtx();
        SourceModInit(apiCtx);
        ImportingModInit(apiCtx);
        
        Assert.True(ImportingMod.Imports.Bindings.ListPeople.IsAvailable);
        string[] names = ["A", "B"];
        IList<ImportingMod.Person> list = ImportingMod.Imports.ListPeople(names);

        Assert.Equal(2, list.Count);
        Assert.False(list.IsReadOnly);
        AssertHasPeopleNamed(names, list);

        var a = list[0];
        var b = list[1];
        
        Assert.Equal("B", b.Name);

        var c = ImportingMod.Imports.CreatePerson("C");
        list.Add(c);
        Assert.Equal(3, list.Count);
        AssertHasPeopleNamed(["A", "B", "C"], list);
        
        Assert.Equal(1, list.IndexOf(b));
        Assert.Equal(2, list.IndexOf(c));
        
        var d = ImportingMod.Imports.CreatePerson("D");

        list.Remove(b);
        AssertHasPeopleNamed(["A", "C"], list);
        list.Insert(1, b);
        AssertHasPeopleNamed(["A", "B", "C"], list);
        list.RemoveAt(0);
        AssertHasPeopleNamed(["B", "C"], list);
        
        Assert.True(list.Contains(b));
        Assert.False(list.Contains(a));

        list[0] = d;
        Assert.NotSame(list[0], d); // Reference equality like this is not guaranteed.
        Assert.Same(list[0].Underlying, d.Underlying);

        var target = new ImportingMod.Person[2];
        list.CopyTo(target, 0);
        AssertHasPeopleNamed(["D", "C"], target);
        
        IEnumerable listAsIEnumerable = list;
        var amt = 0;
        names = ["D", "C"];
        foreach (var x in listAsIEnumerable)
        {
            Assert.IsType<ImportingMod.Person>(x);
            Assert.Equal(names[amt], (x as ImportingMod.Person)!.Name);
            amt++;
        }
        Assert.Equal(list.Count, amt);
        
        list.Clear();
        Assert.Empty(list);
    }
    
    [Fact]
    public void IReadOnlyListIsMarshalled()
    {
        var apiCtx = new ApiCtx();
        SourceModInit(apiCtx);
        ImportingModInit(apiCtx);
        
        Assert.True(ImportingMod.Imports.Bindings.ListPeopleReadOnly.IsAvailable);
        string[] names = ["A", "B"];
        IReadOnlyList<ImportingMod.Person> list = ImportingMod.Imports.ListPeopleReadOnly(names);

        Assert.Equal(2, list.Count);
        AssertHasPeopleNamed(names, list);

        var b = list[1];
        Assert.Equal("B", b.Name);
        Assert.True(list.Contains(b));
        
        IEnumerable listAsIEnumerable = list;
        var amt = 0;
        foreach (var x in listAsIEnumerable)
        {
            Assert.IsType<ImportingMod.Person>(x);
            Assert.Equal(names[amt], (x as ImportingMod.Person)!.Name);
            amt++;
        }
        Assert.Equal(list.Count, amt);
        
        // Send the list back to the source mod:
        Assert.Equal(2, ImportingMod.Imports.CountPeople(list));
    }

    [Fact]
    public void PassingCollectionBackAndForthDoesntCreateLayeredBindingLists()
    {
        var apiCtx = new ApiCtx();
        SourceModInit(apiCtx);
        ImportingModInit(apiCtx);
        
        string[] names = ["A", "B"];
        var list = ImportingMod.Imports.ListPeopleReadOnly(names);
        Assert.IsType<BindingList<SourceMod.Person, ImportingMod.Person>>(list);
        Assert.IsType<List<SourceMod.Person>>((list as IBindingList)!.SourceCollection);
        
        var sentBack = ImportingMod.Imports.PassThrough(list);
        Assert.IsType<BindingList<SourceMod.Person, ImportingMod.Person>>(sentBack);
        Assert.IsType<List<SourceMod.Person>>((sentBack as IBindingList)!.SourceCollection);
    }
    
    void AssertHasPeopleNamed(string[] names, IEnumerable<ImportingMod.Person> people)
    {
        var amt = 0;
        foreach (var p in people)
        {
            Assert.Equal(names[amt], p.Name);
            amt++;
        }
        Assert.Equal(names.Length, amt);
    }

    public partial class ImportingMod
    {
        [ModImport("CoolMod")]
        public sealed partial class Imports : IImported
        {
            public static partial Person CreatePerson(string name);

            public static partial IEnumerable<Person> EnumeratePeople(IEnumerable<string> names);
            
            public static partial IEnumerable<IEnumerable<Person>> EnumeratePeopleGroups(IEnumerable<string> names);
            
            public static partial IList<Person> ListPeople(IEnumerable<string> names);
            
            public static partial IReadOnlyList<Person> ListPeopleReadOnly(IEnumerable<string> names);
            
            public static partial int CountPeople(IReadOnlyList<Person> people);

            public static partial IReadOnlyList<Person> PassThrough(IReadOnlyList<Person> people);
        }
        
        [ModImport("CoolMod.Person")]
        public sealed partial class Person : IImported
        {
            public partial string Name { get; set; }
            
            public partial int Money { get; set; }
            
            public partial string NameLower();
        }
    }

    public class SourceMod
    {
        [ModExport("CoolMod")]
        public static class Exports
        {
            public static Person CreatePerson(string name) => new()
            {
                Name = name,
            };
            
            public static IEnumerable<Person> EnumeratePeople(IEnumerable<string> names)
                => names.Select(CreatePerson).ToList();
            
            public static IEnumerable<IEnumerable<Person>> EnumeratePeopleGroups(IEnumerable<string> names)
                => Enumerable.Range(0, 3).Select(x => names.Select(CreatePerson));
            
            public static IList<Person> ListPeople(IEnumerable<string> names)
                => EnumeratePeople(names).ToList();
            
            public static IReadOnlyList<Person> ListPeopleReadOnly(IEnumerable<string> names)
                => EnumeratePeople(names).ToList();
            
            public static int CountPeople(IReadOnlyList<Person> people) => people.Count;
            
            public static IReadOnlyList<Person> PassThrough(IReadOnlyList<Person> people)
            {
                // Called as part of `PassingCollectionBackAndForthDoesntCreateLayeredBindingLists`, with a BindingList<Person, ImportedPerson>.
                // We expect that such a binding list will be cast back to the original backing collection for perf/correctness.
                Assert.IsType<List<Person>>(people);
                return people;
            }
        }
    
        [ModExport("CoolMod.Person")]
        public sealed class Person : IExported
        {
            public required string Name { get; init; }
            
            public int Money { get; set; }

            public string NameLower() => Name.ToLowerInvariant();
        }
    }
    
    public class SourceModV2
    {
        [ModExport("CoolMod")]
        public static class Exports
        {
            public static Person CreatePerson(string name) => new()
            {
                Name = name,
            };
        }
    
        [ModExport("CoolMod.Person")]
        public sealed class Person : IExported
        {
            private readonly string _name = null!;
            
            public required string Name
            {
                get => _name + " V2";
                init => _name = value;
            }
        }
    }
}