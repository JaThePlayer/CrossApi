using System.Collections;

namespace CrossApi.Tests;

public class BasicUsageTests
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
        Assert.True(ImportingMod.Imports.CreatePerson.IsAvailable);
        var person = ImportingMod.Imports.CreatePerson.Invoke("John Doe");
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
        Assert.False(ImportingMod.Imports.CreatePerson.IsAvailable);
        SourceModInit(apiCtx);
        ShouldBeReady();
    }

    [Fact]
    public void HotReloading()
    {
        var apiCtx = new ApiCtx();
        ImportingModInit(apiCtx);
        
        Assert.False(ImportingMod.Imports.CreatePerson.IsAvailable);
        
        SourceModInit(apiCtx);
        
        Assert.True(ImportingMod.Imports.CreatePerson.IsAvailable);
        var person = ImportingMod.Imports.CreatePerson.Invoke("John Doe");
        Assert.Equal("John Doe", person.Name);
        
        SourceModInitV2(apiCtx);
        Assert.Throws<StaleBindingException>(() => person.Name);
        
        var personB = ImportingMod.Imports.CreatePerson.Invoke("John Doe");
        Assert.Equal("John Doe V2", personB.Name);
    }

    [Fact]
    public void AppropriateExceptionsThrownOnMissingExports()
    {
        var apiCtx = new ApiCtx();
        ImportingModInit(apiCtx);
        
        Assert.False(ImportingMod.Imports.CreatePerson.IsAvailable);
        Assert.Throws<MissingApiMethodException>(() => ImportingMod.Imports.CreatePerson.Invoke(null!));
        
        // Only export api methods, but not api types:
        apiCtx.RegisterType(typeof(SourceMod.Exports));
        Assert.True(ImportingMod.Imports.CreatePerson.IsAvailable);
        
        var person = ImportingMod.Imports.CreatePerson.Invoke("John Doe");
        Assert.False(ImportingMod.Person.NameBinding.IsAvailable);
        Assert.False(ImportingMod.Person.NameBinding.HasGetter);
        Assert.False(ImportingMod.Person.NameBinding.HasSetter);
        Assert.Throws<PropertyNotExportedException>(() => person.Name);
        Assert.Throws<PropertyNotExportedException>(() => person.Name = "test");
    }
    
    [Fact]
    public void AppropriateExceptionThrownOnSettingReadOnlyProp()
    {
        var apiCtx = new ApiCtx();
        SourceModInit(apiCtx);
        ImportingModInit(apiCtx);
        
        var person = ImportingMod.Imports.CreatePerson.Invoke("John Doe");
        // Init-only props are treated as not having an exported setter.
        Assert.Throws<PropertySetterNotExportedException>(() => person.Name = "Other");
    }

    [Fact]
    public void IEnumerableIsMarshalled()
    {
        var apiCtx = new ApiCtx();
        SourceModInit(apiCtx);
        ImportingModInit(apiCtx);
        
        Assert.True(ImportingMod.Imports.EnumeratePeople.IsAvailable);
        string[] names = ["A", "B"];
        AssertHasPeopleNamed(names, ImportingMod.Imports.EnumeratePeople.Invoke(["A", "B"]));

        // ... even when nested
        var groups = ImportingMod.Imports.EnumeratePeopleGroups.Invoke(["A", "B"]);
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
        
        Assert.True(ImportingMod.Imports.ListPeople.IsAvailable);
        string[] names = ["A", "B"];
        IList<ImportingMod.Person> list = ImportingMod.Imports.ListPeople.Invoke(names);

        Assert.Equal(2, list.Count);
        Assert.False(list.IsReadOnly);
        AssertHasPeopleNamed(names, list);

        var a = list[0];
        var b = list[1];
        
        Assert.Equal("B", b.Name);

        var c = ImportingMod.Imports.CreatePerson.Invoke("C");
        list.Add(c);
        Assert.Equal(3, list.Count);
        AssertHasPeopleNamed(["A", "B", "C"], list);
        
        Assert.Equal(1, list.IndexOf(b));
        Assert.Equal(2, list.IndexOf(c));
        
        var d = ImportingMod.Imports.CreatePerson.Invoke("D");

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
        
        Assert.True(ImportingMod.Imports.ListPeopleReadOnly.IsAvailable);
        string[] names = ["A", "B"];
        IReadOnlyList<ImportingMod.Person> list = ImportingMod.Imports.ListPeopleReadOnly.Invoke(names);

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
        Assert.Equal(2, ImportingMod.Imports.CountPeople.Invoke(list));
    }

    [Fact]
    public void PassingCollectionBackAndForthDoesntCreateLayeredBindingLists()
    {
        var apiCtx = new ApiCtx();
        SourceModInit(apiCtx);
        ImportingModInit(apiCtx);
        
        string[] names = ["A", "B"];
        var list = ImportingMod.Imports.ListPeopleReadOnly.Invoke(names);
        Assert.IsType<BindingList<SourceMod.Person, ImportingMod.Person>>(list);
        Assert.IsType<List<SourceMod.Person>>((list as IBindingList)!.SourceCollection);
        
        var sentBack = ImportingMod.Imports.PassThrough.Invoke(list);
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

    public class ImportingMod
    {
        [ModImport("CoolMod")]
        public static partial class Imports
        {
            // once we have sourcegen:
            // public static partial Person CreatePerson(string name);

            public static IFuncBinding<string, Person> CreatePerson = null!;
            
            public static IFuncBinding<IEnumerable<string>, IEnumerable<Person>> EnumeratePeople = null!;
            
            public static IFuncBinding<IEnumerable<string>, IEnumerable<IEnumerable<Person>>> EnumeratePeopleGroups = null!;
            
            public static IFuncBinding<IEnumerable<string>, IList<Person>> ListPeople = null!;
            
            public static IFuncBinding<IEnumerable<string>, IReadOnlyList<Person>> ListPeopleReadOnly = null!;
            
            public static IFuncBinding<IReadOnlyList<Person>, int> CountPeople = null!;
            
            public static IFuncBinding<IReadOnlyList<Person>, IReadOnlyList<Person>> PassThrough = null!;
        }
        
        [ModImport("CoolMod.Person")]
        public sealed partial class Person : IImported
        {
            // Once sourcegen exists:
            //public partial string Name { get; }
            //public partial string NameLower();
            
            // Will be generated:
            static void IImported.ImportBindings(IImportCtx ctx, IExportData person)
            {
                NameBinding = person.CreatePropertyBinding<Person, string>(nameof(Name));
                _moneyBinding = person.CreatePropertyBinding<Person, int>(nameof(Money));
                _nameLowerBinding = person.CreateFuncBinding<IFuncBinding<Person, string>>(nameof(NameLower));
            }

            public IExported Underlying { get; set; } = null!;

            internal static IPropertyBinding<Person, string> NameBinding = null!;
            private static IPropertyBinding<Person, int> _moneyBinding = null!;
            private static IFuncBinding<Person, string> _nameLowerBinding = null!;
            
            public string Name
            {
                get => NameBinding.Get(this);
                set => NameBinding.Set(this, value);
            }
            
            public int Money
            {
                get => _moneyBinding.Get(this);
                set => _moneyBinding.Set(this, value);
            }
            
            public string NameLower() => _nameLowerBinding.Invoke(this);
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
            //[ExportProp(PropExport.Get)] once we have sourcegen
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