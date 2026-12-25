---
title: "Movie finder: a first container"
description: A program that looks for films, where the configuration decides which class delivers them.
---

This program prints the films of one director. The class that searches doesn't know where the films come from: the configuration connects it with a class that reads them from a text file.

## Run it

```sh
cd examples/Spring/Spring.IoCQuickStart.MovieFinder/src
dotnet run
```

```text
INFO  - ApplicationContext Refresh: Completed
DEBUG - Searching for movie...
DEBUG - Movie Title = 'La vita e bella', Director = 'Roberto Benigni'.
DEBUG - Movie Title = 'La vita e bella 2', Director = 'Roberto Benigni'.
DEBUG - MovieApp Done.
```

Start it in this folder, because it looks for `movies.txt` in the current one. Elsewhere it logs a `FileNotFoundException` with the path where it looked. The [code is on GitHub](https://github.com/spring-projects/spring-net/tree/main/examples/Spring/Spring.IoCQuickStart.MovieFinder).

## A class says what it needs

`MovieLister` has a property for the object that delivers the films, and never creates one:

<!-- snippet: movie-finder-property+movie-finder-search title="MovieLister.cs" {2,16} -->
```csharp title="MovieLister.cs" {2,16}
[Required]
public IMovieFinder MovieFinder
{
    get
    {
        return _movieFinder;
    }
    set
    {
        _movieFinder = value;
    }
}

public Movie [] MoviesDirectedBy (string director)
{
    IList allMovies = _movieFinder.FindAll ();
    IList movies = new ArrayList ();
    foreach (Movie m in allMovies)
    {
        if (director.Equals (m.Director))
        {
            movies.Add (m);
        }
    }
    return (Movie []) ArrayList.Adapter (movies).ToArray (typeof (Movie));
}
```
<!-- endsnippet -->

`IMovieFinder` has one method, `FindAll`. Two classes implement it: `ColonDelimitedMovieFinder` reads a text file, and `SimpleMovieFinder` has one film in its code.

`[Required]` stops the start if the configuration forgets the property. It works because the configuration also has a `RequiredAttributeObjectPostProcessor`. In new code, [ask in the constructor](../container/injection.md): then C# demands the finder, and you need neither.

## The configuration connects the objects

<!-- snippet: movie-finder-objects title="App.config" {3} -->
```xml title="App.config" {3}
<object id="MyMovieLister"
        type="Spring.IocQuickStart.MovieFinder.MovieLister, Spring.IocQuickStart.MovieFinder">
  <property name="MovieFinder" ref="AnotherMovieFinder"/>
</object>

<!-- Has its films in the code. -->
<object id="MyMovieFinder"
        type="Spring.IocQuickStart.MovieFinder.SimpleMovieFinder, Spring.IocQuickStart.MovieFinder"/>

<!-- Reads its films from a text file. -->
<object id="AnotherMovieFinder"
        type="Spring.IocQuickStart.MovieFinder.ColonDelimitedMovieFinder, Spring.IocQuickStart.MovieFinder">
  <constructor-arg index="0" value="movies.txt"/>
</object>
```
<!-- endsnippet -->

`ref` names another object, and `value` is text. The constructor of `ColonDelimitedMovieFinder` wants a `FileInfo`, so the container [converts the text](../container/type-conversion.md).

## The program asks for the first object

<!-- snippet: movie-finder-context+movie-finder-program title="Program.cs" -->
```csharp title="Program.cs"
IApplicationContext ctx = ContextRegistry.GetContext();

MovieLister lister = (MovieLister) ctx.GetObject("MyMovieLister");
Movie[] movies = lister.MoviesDirectedBy("Roberto Benigni");
```
<!-- endsnippet -->

`ContextRegistry.GetContext()` starts the container with the section `<spring>` of `App.config`. The program asks for the lister only, and gets it with its finder.

New programs don't need `App.config`: [Start a container](../container/index.md) shows how to start with a class or an XML file.

## Exchange the finder

In `App.config`, change `ref="AnotherMovieFinder"` to `ref="MyMovieFinder"`, and run the program again. Now it finds one film, the one in the code of `SimpleMovieFinder`. No class has changed.

In the same way, a test gives `MovieLister` a finder of its own, [without a container](../testing/unit-tests.md).

## The same without XML

`Program.cs` has three more methods, which nothing calls. They describe the objects with `ObjectDefinitionBuilder`, by the names of properties as text. In 4.x, write [a configuration class](../container/code-configuration.md) instead: it is shorter, and the compiler checks it.

## Next

- [Container, objects and definitions](../start/concepts.md) explains the words.
- [Move an XML configuration to code](xml-to-code.md) shows both for the same objects.
