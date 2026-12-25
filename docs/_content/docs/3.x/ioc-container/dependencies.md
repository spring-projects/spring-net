---
title: "Dependencies"
description: "Inject values, collections and other objects through constructors, properties and methods."
---

<div id="objects-dependencies"></div>

A typical enterprise application does not consist of a single object. Even the simplest application has a few objects that work together to present what the end-user sees as a coherent application. This next section explains how you go from defining a number of object definitions that stand-alone to a fully realized application where objects collaborate to achieve a goal.

## Dependency injection {#objects-factory-collaborators}

Dependency injection (DI) is a process whereby objects define their dependencies, that is, the other objects they work with, only through constructor arguments and properties that are set on the object instance after it is constructed. (Factory methods may be considered a special case of providing constructor arguments for the purposes of this description). The container injects these dependencies when it creates the object. This process is fundamentally the inverse to the case when the object itself is controlling the instantiation or location of its dependencies by using direct construction of classes, or the Service Locator pattern. The inverting of this responsibility is why the name Inversion of Control (IoC) is used to describe the container's actions.

Code is cleaner when using DI and decoupling is more effective when objects are provided with their dependencies. The object does not look up its dependencies, and does not know the location or class of the dependencies. Long sections of initialization code that you used to hide in a #region tag simply go away, and are placed by container configuration meta data. One can also consider this clean up an application of the principal of Separation of Concerns. Before using DI, you class was responsible for business logic AND its configuration, it was concerns with doing more than one thing. DI removes the responsibility of configuration from the class, leaving it only with a single purpose, as the location of business logic. Furthermore, since you class does not know the location of its dependencies these classes also become easier to test, in particular when the dependencies are interfaces or abstract base classes allowing for stub or mock implementation to be used in unit tests.

Dependency injection exists in two major variants, Constructor-based dependency injection and Setter-based dependency injection.

### Constructor-based dependency injection {#objects-ctor-injection}

Constructor-based DI is accomplished by the container invoking a constructor with a number of arguments, each representing a dependency. Calling a static factory method with specific arguments to construct the object is nearly equivalent, and this discussion treats arguments to a constructor and to a static factory method similarly. The following example shows a class that can only be dependency-injected with constructor injection. Notice that there is nothing special about this class (no container specific interfaces, base classes or attributes)

```csharp
public class SimpleMovieLister
{
  // the SimpleMovieLister has a dependency on a MovieFinder
  private IMovieFinder movieFinder;

  // a constructor so that the Spring container can 'inject' a MovieFinder
  public MovieLister(IMovieFinder movieFinder)
  {
    this.movieFinder = movieFinder;
  }

  // business logic that actually 'uses' the injected IMovieFinder is omitted...

}
```

#### Constructor argument resolution {#objects-ctor-arg-resolution}

Constructor argument resolution matching occurs using the argument's type. If ambiguity exists in the constructor arguments of a object definition, then the order in which the constructor arguments are defined in a object definition is the order in which those arguments are supplied to the appropriate constructor when the object being instantiated. Consider the following class:

```csharp
namespace X.Y
{
    public class Foo
    {
        public Foo(Bar bar, Baz baz)
        {
           // ...
        }
    }
}
```

No potential ambiguity exists, assuming of course that Bar and Baz classes are not related by inheritance. Thus the following configuration will work just fine, and you do not need to specify the constructor argument indexes and / or types explicitly in the `<contructor-arg/>` element.

```xml
<object id="foo" type="X.Y.Foo, Example">
  <constructor-arg ref="bar"/>
  <constructor-arg ref="baz"/>
</object>

<object id="bar" type="X.Y.Bar, Example"/>
<object id="baz" type="X.Y.Baz, Example"/>
```

When another object is referenced, the type is known, and matching can occur (as was the case with the preceding example).

When a simple type is used, such as `<value>true<value>`, Spring cannot determine the type of the value, and so cannot match by type without help. Consider the following class:

```csharp
using System;

namespace SimpleApp
{
  public class ExampleObject
  {
    private int years;              //No. of years to the calculate the Ultimate Answer

    private string ultimateAnswer;  //The Answer to Life, the Universe, and Everything

    public ExampleObject(int years, string ultimateAnswer)
    {
       this.years = years;
       this.ultimateAnswer = ultimateAnswer;
    }

}
```

##### Constructor argument type matching {#objects-ctor-arg-type-matching}

In the preceding scenario, the container *can* use type matching with simple types by explicitly specifying the type of the constructor argument using the `'type'` attribute. For example:

```xml
<object name="exampleObject" type="SimpleApp.ExampleObject, SimpleApp">
  <constructor-arg type="int" value="7500000"/>
  <constructor-arg type="string" value="42"/>
</object>
```

The type attribute specifies the `System.Type` of the constructor argument, such as System.Int32. Alias' are available to for common simple types (and their array equivalents). These alias' are...

**Type aliases**

| Type | Alias' | Array Alias' |
| --- | --- | --- |
| System.Char | char, Char | char\[], Char() |
| System.Int16 | short, Short | short\[], Short() |
| System.Int32 | int, Integer | int\[], Integer() |
| System.Int64 | long, Long | long\[], Long() |
| System.UInt16 | ushort | ushort\[] |
| System.UInt32 | uint | uint\[] |
| System.UInt64 | ulong | ulong\[] |
| System.Float | float, Single | float\[], Single() |
| System.Double | double, Double | double\[], Double() |
| System.Date | date, Date | date\[], Date() |
| System.Decimal | decimal, Decimal | decimal\[], Decimal() |
| System.Bool | bool, Boolean | bool\[], Boolean() |
| System.String | string, String | string\[], String() |

##### Constructor argument Index {#objects-ctor-arg-index}

Use the `index` attribute to specify explicitly the index of constructor arguments. For example:

```xml
<object name="exampleObject" type="SimpleApp.ExampleObject, SimpleApp">
  <constructor-arg index="0" value="7500000"/>
  <constructor-arg index="1" value="42"/>
</object>
```

In addition to resolving the ambiguity of multiple simple values, specifying an index also resolves ambiguity where a constructor has two arguments of the same type. Note that the *index is 0 based*.

##### Constructor arguments by name {#objects-ctor-arg-by-name}

You can specify constructor argumetn by name using `name` attribute of the `<constructor-arg>` element.

```xml
<object name="exampleObject" type="SimpleApp.ExampleObject, SimpleApp">
  <constructor-arg name="years" value="7500000"/>
  <constructor-arg name="ultimateAnswer" value="42"/>
</object>
```

### Setter-based dependency injection {#objects-setter-injection}

Setter-based DI is accomplished by the container invoking setter properties on your objects after invoking a no-argument constructor or no-argument static factory method to instantiate your object.

The following eample shows a class that can only be dependency injected using pure setter injection.

```csharp
public class MovieLister
{
  private IMovieFinder movieFinder;

  public IMovieFinder MovieFinder
  {
      set
      {
          movieFinder = value;
      }
  }

  // business logic that actually 'uses' the injected IMovieFinder is omitted...
}
```

:::note[Constructor-based or setter-based DI?]

The Spring team generally advocates the usage of setter injection, since a large number of constructor arguments can get unwieldy, especially when some properties are optional. The presence of setter properties also makes objects of that class amenable to reconfigured or reinjection later. Managment through WMI is a compelling use case.

Some purists favor constructor-based injection. Supplying all object dependencies means that the object is always returned to client (calling) code in a totally initialized state. The disadvantage is that the object becomes less amenable to reconfiguration and re-injection.

Use the DI that makes the most sense for a particular class. Sometimes, when dealing with third-party classes to which you do not have the source, the choice is made for you. A legacy class may not expose any setter methods, and so constructor injection is the only available DI.

Since you can mix both, Constructor- and Setter-based DI, it is a good rule of thumb to use constructor arguments for mandatory dependencies and setters for optional dependencies.

:::

The `IAppliationContext` supports constructor- and setter-based DI for the objects it manages. It also supports setter-based DI after some dependencies have already been supplied via the constructor approach..

The configuration for the dependencies comes in the form of the `IObjectDefinition` class, which is used together with `TypeConverters` to know how to convert properties from one format to another. However, most users of Spring.NET will not be dealing with these classes directly (that is programatically), but rather with an XML definition file which will be converted internally into instances of these classes, and used to load an entire Spring IoC container instance. Refer to [Type conversion](../object-wrapper-and-type-conversion.md#objects-objects-conversion) for more information regarding type conversion, and how you can design your classes to be convertible by Spring.NET.

The container resolves object dependeices as:

1. The `IApplicationContext` is created and initialized with a configuration that describes all the objects. Most Spring.NET users use an `IObjectFactory` or `IApplicationContext` variant that supports XML format configuration files.
2. Each object has dependencies expressed in the form of properties, constructor arguments, or arguments to the static-factory method if you are using that instead of a normal constructor. These dependencies apre provided to the object, *when the object is actually created*.
3. Each property or constructor argument is either an actual definition of the value to set, or a reference to another object in the container.
4. Each property or constructor argument which is a value must be able to be converted from whatever format it was specified in, to the actual `System.Type` of that property or constructor argument. By default Spring.NET can convert a value supplied in string format to all built-in types, such as `int`, `long`, `string`, `bool`, etc.

The Spring container validates the configuration of each object as the container is created, including the validation of whether object reference properties refer to valid object. However, the object properties themselves are not set until the object is actually created. Objects that are defined as singletons and set to be pre-instantiated, are created when the container is created. Otherwise, the object is created only when it is requested. Creation of an object potentially causes a graph of objects to be created as the objects dependencies and its dependencies' dependencies (and so on) are created and assigned.

:::note[Circular Dependencies]

If you are using predominantly constructor injection it is possible to create unresolvable circular dependency scenario.

For example: Class A, which requires an instance of class B to be provided via constructor injection, and class B, which requires an instance of class A to be provided via constructor injection. If you configure objects for classes A and B to be injected into each other, the Spring IoC container detects this circular reference at runtime, and throw a `ObjectCurrentlyInCreationException`.

One possible solution to this issue is to edit the source code of some of your classes to be configured via setters instead of via constructors. Alternatively, avoid constructor injection and stick to setter injection only. In other words, although it is not recommended, you can configure circular dependencies with setter injection.

Unlike the typical case (with no circular dependencies), a circular dependency between object A and object B will force one of the objects to be injected into the other prior to being fully initialized itself (a classic chicken/egg scenario).

:::

You can generally trust Spring.NET to do the right thing. It detects configuration problems, such as references to non-existent object definitions and circular dependencies, at container load-time. Spring sets properties and resolves dependencies as late as possible, which is when the object is actually created. This means that a Spring container which has loaded correctly can later generate an exception when you request an object if there is a problem creating that object or one of its dependencies. For example, the object throws an exception as a result of a missing or invalid property. This potentially delayed visibility of some configuration issues is why `IApplicationContext` by default pre-instantiate singleton objects. At the cost of some upfront time and memory to create these objects before they are actually needed, you discover configuration issues when the `IApplicationContext` is created, not later. If you wish, you can still override this default behavior and set any of these singleton objects will lazy-initialize, rather than be pre-instantiated.

If no circular dependencies exist, when one or more collaborating objects are being injected into a dependent object, each collaborating object is *totally* configured prior to being passed into the dependent object. This means that if object A has a dependency on object B, the Spring IoC container completely configures object B prior to invoking the setter method on object A. In other words, the object is instantiated (if not a pre-instantiated singleton), its dependencies are set, and the relevant lifecycle methods (such as a configured init method or the `IIntializingObject` callback method) will all be invoked.

### Examples of dependency injection {#objects-di-examples}

First, an example of using XML-based configuration meta data for setter-based DI. A small part of a Spring XML configuration file specifying some object definitions:

```xml
<object id="exampleObject" type="Examples.ExampleObject, ExamplesLibrary">

    <!-- setter injection using the ref attribute -->
    <property name="objectOne" ref="anotherExampleObject"/>
    <property name="objectTwo" ref="yetAnotherObject"/>
    <property name="IntegerProperty" value="1"/>
</object>

<object id="anotherExampleObject" type="Examples.AnotherObject, ExamplesLibrary"/>
<object id="yetAnotherObject" type="Examples.YetAnotherObject, ExamplesLibrary"/>
```

```csharp
[C#]
public class ExampleObject
{
  private AnotherObject objectOne;
  private YetAnotherObject objectTwo;
  private int i;

  public AnotherObject ObjectOne
  {
    set { this.objectOne = value; }
  }

  public YetAnotherObject ObjectTwo
  {
    set { this.objectTwo = value; }
  }

  public int IntegerProperty
  {
    set { this.i = value; }
  }
}
```

In the preceding example, setters have been declared to match against the properties specified in the XML file. Find below an example of using constructor-based DI.

```xml
<object id="exampleObject" type="Examples.ExampleObject, ExamplesLibrary">
    <constructor-arg name="objectOne" ref="anotherExampleObject"/>
    <constructor-arg name="objectTwo" ref="yetAnotherObject"/>
    <constructor-arg name="IntegerProperty" value="1"/>
</object>

<object id="anotherExampleObject" type="Examples.AnotherObject, ExamplesLibrary"/>
<object id="yetAnotherObject" type="Examples.YetAnotherObject, ExamplesLibrary"/>
```

```vb
[Visual Basic.NET]
Public Class ExampleObject

    Private myObjectOne As AnotherObject
    Private myObjectTwo As YetAnotherObject
    Private i As Integer

    Public Sub New (
        anotherObject as AnotherObject,
        yetAnotherObject as YetAnotherObject,
        i as Integer)

        myObjectOne = anotherObject
        myObjectTwo = yetAnotherObject
        Me.i = i
    End Sub
End Class
```

The constructor arguments specified in the object definition will be used to pass in as arguments to the constructor of the `ExampleObject`.

Now consider a variant of this where instead of using a constructor, Spring is told to call a static factory method to return an instance of the object

```xml
<object id="exampleObject" type="Examples.ExampleFactoryMethodObject, ExamplesLibrary"
     factory-method="CreateInstance">
    <constructor-arg name="objectOne" ref="anotherExampleObject"/>
    <constructor-arg name="objectTwo" ref="yetAnotherObject"/>
    <constructor-arg name="intProp" value="1"/>
</object>

<object id="anotherExampleObject" type="Examples.AnotherObject, ExamplesLibrary"/>
<object id="yetAnotherObject" type="Examples.YetAnotherObject, ExamplesLibrary"/>
```

```csharp
[C#]
public class ExampleFactoryMethodObject
{
  private AnotherObject objectOne;
  private YetAnotherObject objectTwo;
  private int i;

  // a private constructor
  private ExampleFactoryMethodObject()
  {
  }

  public static ExampleFactoryMethodObject CreateInstance(AnotherObject objectOne,
                               YetAnotherObject objectTwo,
                               int intProp)
  {
    ExampleFactoryMethodObject fmo = new ExampleFactoryMethodObject();
    fmo.AnotherObject = objectOne;
    fmo.YetAnotherObject = objectTwo;
    fmo.IntegerProperty = intProp;
    return fmo;
  }

  // Property definitions

}
```

Arguments to the static factory method are supplied via `<constructor-arg/>` elements, exactly the same as if a constructor had actually been used. The type of the class being returned by the factory method does not have to be of the same type as the class which contains the static factory method, although in this example it is. An instance (non-static) factory method would be used in an essentially identical fashion (aside from the use of the `factory-object` attribute instead of the `type` attribute), so will not be detailed here.

Note that Setter Injection and Constructor Injection are not mutually exclusive. It is perfectly reasonable to use both for a single object definition, as can be seen in the following example:

```xml
<object id="exampleObject" type="Examples.MixedIocObject, ExamplesLibrary">
    <constructor-arg name="objectOne" ref="anotherExampleObject"/>
    <property name="objectTwo" ref="yetAnotherObject"/>
    <property name="IntegerProperty" value="1"/>
</object>

<object id="anotherExampleObject" type="Examples.AnotherObject, ExamplesLibrary"/>
<object id="yetAnotherObject" type="Examples.YetAnotherObject, ExamplesLibrary"/>
```

```csharp
[C#]
public class MixedIocObject
{
  private AnotherObject objectOne;
  private YetAnotherObject objectTwo;
  private int i;

  public MixedIocObject (AnotherObject obj)
  {
    this.objectOne = obj;
  }

  public YetAnotherObject ObjectTwo
  {
    set { this.objectTwo = value; }
  }

  public int IntegerProperty
  {
    set { this.i = value; }
  }
}
```

## Dependencies and configuration in detail {#object-factory-properties-detailed}

As mentioned in the previous section, you can define object properties and constructor arguments as either references to other managed objects (collaborators), or as values defined inline. Spring's XML-based configuration meta data supports sub-element types within its `<property/>` and `<constructor-arg/>` elements for this purpose.

### Straight values (primitives, `strings`, and so on) {#objects-simple-values}

The `value` attribute of the `<property/>` element specifies a property or constructor argument as a human-readable string representation. As mentioned previously, `TypeConverter` instances are used to convert these string values from a `System.String` to the actual property or argument type.

In the following example, we use a `SqlConnection` from the `System.Data.SqlClient` namespace. This class (like many other existing classes) can easily configured by Spring as it offers a convenient public property for configuration of its `ConnectionString` property.

```xml
<objects xmlns="http://www.springframework.net">
  <object id="myConnection" type="System.Data.SqlClient.SqlConnection">
      <!-- results in a call to the setter of the ConnectionString property -->
      <property
          name="ConnectionString"
          value="Integrated Security=SSPI;database=northwind;server=mySQLServer"/>
  </object>
</objects>
```

#### The idref element

An idref element is simply an error-proof way to pass the *id* (string value - not a reference) of another object in the container to a `<constructor-arg/>` or `<property/>` element.

```xml
<object id="theTargetObject" type="...">
   . . .
</object>

<object id="theClientObject" type="...">
  <property name="targetName">
    <idref object="theTargetObject"/>
  </property>
</object>
```

This above object definition snipped is *exactly* equivalent (at runtime) to the following snippit:

```xml
<object id="theTargetObject" type="...">
  . . .
</object>

<object id="theClientObject" type="...">
  <property name="targetName" value="theTargetObject"/>
</object>
```

The first form is preferable to the second is that using the `idref` tag allows the container to validate *at deployment time* that the referenced, named object actually exists. In the second variation, no validation is performed on the value that is passed to the `targetName` property of the client object. Typos are only discovered (with most likely fatal results) when the 'client' object is actually instantiated. If the 'client' object is a prototype object, this typo and the resulting exception may only be discovered long after the container is deployed.

Additionally, if the reference object is in the same XML unit, and the object name is the object *id*, you can use the `local` attribute which allows the XML parser itself to validate the object name earlier, at XML document parse time.

```xml
<property name="targetName">
  <idref local="theTargetObject"/>
</property>
```

#### Whitespace Handling

Usually all leading and trailing whitespaces are trimmed from a \<value /> element's text. In some cases it is necessary to maintain whitespaces exactly as they are written into the xml element. The parser does understand the xml:space attribute in this case:

```xml
<property name="myProp">
  <value xml:space="preserve"> &#x000a;&#x000d;&#x0009;</value>
</property>
```

The above configuration will result in the string " \n\r\t". Note, that you don't have to explicitly specify the 'xml' namespace on top of your configuration.

### References to other objects (collaborators) {#objects-ref-element}

The `ref` element is the final element allowed inside a `<constructor-arg/>` or `<property/>` definition element. Here you set the value of the specified property to be a reference to another object (a collaborator) managed by the container. The referenced object is a dependency of the object whose property will be set, and it is initialized on demand as needed before the property is set. (If the collaborator is a singleton object it may be initialized already by the container.) All references are ultimately just a reference to another object. Scoping and validation depend on whether you specify the id/name of the object through the `object`, `local`, or `parent` attributes.

Specifying the target object through the `object` attribute of the `ref` tag is the most general form, and allows creation of a reference to any object in the same container or parent container, regardless of whether it is in the same XML file. The value of the `object` attribute may be the same as the `id` attribute of the target object, or as one of the values in the `name` attribute of the target object.

```xml
<ref object="someObject"/>
```

Specifying the target object by using the `local` attribute leverages the ability of the XML parser to validate XML id references within the same file. The value of the `local` attribute must be the same as the `id` attribute of the target object. The XML parser will issue an error if no matching element is found in the same file. As such, using the local variant is the best choice (in order to know about errors are early as possible) if the target object is in the same XML file.

```xml
<ref local="someObject"/>
```

Specifying the target object through the `parent` attribute creates a reference to an object that is in a parent container of the current container. The value of the '`parent`' attribute may be the same as either the '`id`' attribute of the target object, or one of the values in the '`name`' attribute of the target object, and the target object must be in a parent container to the current one. You use this object reference variant mainly when you have a hierarchy of containers and you want to wrap an existing object in a parent container with some sort of proxy which will have the same name as the parent object.

```xml
<!-- in the parent context -->
<object id="AccountService" type="MyApp.SimpleAccountService, MyApp">
  <!-- insert dependencies as required as here -->
</object>
```

```xml
<!-- in the child (descendant) context -->
<object id="AccountService" <-- notice that the name of this object is the same as the name of the 'parent' object
        type="Spring.Aop.Framework.ProxyFactoryObject, Spring.Aop">
  <property name="target">
    <ref parent="AccountService"/> <-- notice how we refer to the parent object -->
  </property>
  <!-- insert other configuration and dependencies as required as here -->
</object>
```

### Inner objects {#objects-inline-object}

An `<object/>` element inside the `<constructor-arg/>` or `<property/>` element defines so called inner object.

```xml
<object id="outer" type="...">

  <!-- Instead of using a reference to target, just use an inner object -->

  <property name="target">
    <object type="ExampleApp.Person, ExampleApp">
      <property name="name" value="Tony"/>
      <property name="age" value="51"/>
    </object>
  </property>
</object>
```

An inner object definition does not require a defined id or name; the container ignores these values. It also ignores the `scope` flag. Inner object are *always* anonymous and they are *always* scoped as prototypes. It is not possible to inject inner objects into collaborating objects other than into the enclosing object.

### Setting collection values {#objects-collections-values}

The `list`, `set`, `name-values` and `dictionary` elements allow properties and arguments of the type `IList`, `ISet`, `NameValueCollection` and `IDictionary`, respectively, to be defined and set.

```xml
<objects xmlns="http://www.springframework.net">
  <object id="moreComplexObject" type="Example.ComplexObject">
      <!--
      results in a call to the setter of the SomeList (System.Collections.IList) property
      -->
      <property name="SomeList">
          <list>
              <value>a list element followed by a reference</value>
              <ref object="myConnection"/>
          </list>
      </property>
      <!--
      results in a call to the setter of the SomeDictionary (System.Collections.IDictionary) property
      -->
      <property name="SomeDictionary">
          <dictionary>
              <entry key="a string => string entry" value="just some string"/>
              <entry key-ref="myKeyObject" value-ref="myConnection"/>
          </dictionary>
      </property>
      <!--
      results in a call to the setter of the SomeNameValue (System.Collections.NameValueCollection) property
      -->
      <property name="SomeNameValue">
          <name-values>
              <add key="HarryPotter" value="The magic property"/>
              <add key="JerrySeinfeld" value="The funny (to Americans) property"/>
          </name-values>
      </property>
      <!--
      results in a call to the setter of the SomeSet (Spring.Collections.ISet) property
      -->
      <property name="someSet">
          <set>
              <value>just some string</value>
              <ref object="myConnection"/>
          </set>
      </property>
  </object>
</objects>
```

Many classes in the BCL expose only read-only properties for collection classes. When Spring.NET encounters a read-only collection, it will configure the collection by using the getter property to obtain a reference to the collection class and then proceed to add the additional elements to the existing collection. This results in an additive behaviour for collection properties that are exposed in this manner.

*The value of a Dictionary entry, or a set value, can also again be any of the following elements:*

```text
(object | ref | idref | expression | list | set | dictionary |
      name-values | value | null)
```

The shortcut forms for value and references are useful to reduce XML verbosity when setting collection properties. See [Value and ref shortcut forms](#objects-shortcutforms) for more information.

### Setting generic collection values {#objects-generic-collections-values}

Spring supports setting values for classes that expose properties based on the generic collection interfaces `IList<T>` and `IDictionary<TKey, TValue>`. The type parameter for these collections is specified by using the XML attribute `element-type` for `IList<T>` and the XML attributes `key-type` and `value-type` for `IDictionary<TKey, TValue>`. The values of the collection are automatically converted from a string to the appropriate type. If you are using your own user-defined type as a generic type parameter you will likely need to register a custom type converter. Refer to [Type conversion](type-conversion.md) for more information. The implementations of `IList<T>` and `IDictionary<TKey, TValue>` that is created are `System.Collections.Generic.List` and `System.Collections.Generic.Dictionary`.

The following class represents a lottery ticket and demonstrates how to set the values of a generic IList.

```csharp
public class LotteryTicket {

  List<int> list;

  DateTime date;

  public List<int> Numbers {
    set { list = value; }
    get { return list; }
  }

  public DateTime Date {
    get { return date; }
    set { date = value; }
  }
}
```

The XML fragment that can be used to configure this class is shown below

```xml
<object id="MyLotteryTicket" type="GenericsPlay.Lottery.LotteryTicket, GenericsPlay">
  <property name="Numbers">
    <list element-type="int">
      <value>11</value>
      <value>21</value>
      <value>23</value>
      <value>34</value>
      <value>36</value>
      <value>38</value>
    </list>
  </property>
  <property name="Date" value="4/16/2006"/>
</object>
```

The following shows the definition of a more complex class that demonstrates the use of generics using the `Spring.Expressions.IExpression` interface as the generic type parameter for the IList element-type and the value-type for IDictionary. `Spring.Expressions.IExpression` has an associated type converter, `Spring.Objects.TypeConverters.ExpressionConverter` that is already pre-registered with Spring.

```csharp
public class GenericExpressionHolder
{
    private System.Collections.Generic.IList<IExpression> expressionsList;

    private System.Collections.Generic.IDictionary<string,IExpression> expressionsDictionary;

    public System.Collections.Generic.IList<IExpression> ExpressionsList
    {
        set { this.expressionsList = value; }
    }

    public System.Collections.Generic.IDictionary<string, IExpression> ExpressionsDictionary
    {
        set { this.expressionsDictionary = value; }
    }

    public IExpression this[int index]
    {
        get
        {
            return this.expressionsList[index];
        }
    }

    public IExpression this[string key]
    {
        get { return this.expressionsDictionary[key]; }
    }
}
```

An example XML configuration of this class is shown below

```xml
<object id="genericExpressionHolder"
    type="Spring.Objects.Factory.Xml.GenericExpressionHolder,
    Spring.Core.Tests">
    <property name="ExpressionsList">
        <list element-type="Spring.Expressions.IExpression, Spring.Core">
            <value>1 + 1</value>
            <value>date('1856-7-9').Month</value>
            <value>'Nikola Tesla'.ToUpper()</value>
            <value>DateTime.Today > date('1856-7-9')</value>
        </list>
    </property>
    <property name="ExpressionsDictionary">
        <dictionary key-type="string" value-type="Spring.Expressions.IExpression, Spring.Core">
            <entry key="zero">
                <value>1 + 1</value>
            </entry>
            <entry key="one">
                <value>date('1856-7-9').Month</value>
            </entry>
            <entry key="two">
                <value>'Nikola Tesla'.ToUpper()</value>
            </entry>
            <entry key="three">
                <value>DateTime.Today > date('1856-7-9')</value>
            </entry>
        </dictionary>
    </property>
</object>
```

### Collection Merging

As of Spring 1.3, the container supports the merging of collections. An application developer can define a parent-style `<list/>`, `<dictionary/>`, `<set/>` or `<name-value/>` element, and have child-style `<list/>`, `<dictionary/>`, `<set/>` or `<name-value/>` elements inherit and override values from the parent collection. That is, the child collection's values are the result of merging the elements of the parent and child collections, with the child's collection elements overriding values specified in the parent collection.

*This section on merging discusses the parent-child object mechanism. Readers unfamiliar with parent and child object definitions may wish to read the [relevant section](object-definition-inheritance.md) before continuing.*

The following example demonstrates collection merging:

```xml
<object id="parent" abstract="true" type="Example.ComplexObject, Examples">
  <property name="AdminEmails">
    <name-values>
      <add key="administrator" value="administrator@example.com"/>
      <add key="support" value="support@example.com"/>
    </name-values>
  </property>
</object>

<object id="child" parent="parent" >
  <property name="AdminEmails">
    <!-- the merge is specified on the *child* collection definition -->
    <name-values merge="true">
      <add key="sales" value="sales@example.com"/>
      <add key="support" value="support@example.co.uk"/>
    </name-values>
  </property>
</object>
```

Notice the use of the `merge=true` attribute on the `<name-values/>` element of the `AdminEmails` property of the child object definition. When the child object is resolved and instantiated by the container, the resulting instance has an `AdminEmails` Properties collection that contains the result of the merging of the child's `AdminEmails` collection with the parent's `AdminEmails` collection:

```text
administrator=administrator@example.com  // from parent
sales=sales@example.com                  // from child
support=support@example.co.uk            // overridden by child
```

The child Properties collection's value set inherits all property elements from the parent `<name-values/>`, and the child's value for the support value overrides the value in the parent collection. This merging behaviour applies similarly to the `<list/>`, `<dictionary/>`, and `<set/>` collection types. In the specific case of the `<list/>` element, the semantics associated with the `IList` collection type, that is, the notion of an ordered collection of values, is maintained; the parent's values precede all of the child list's values. In the case of the `IDictionary`, `ISet`, and `NameValue` collection types, no ordering exists. Hence no ordering semantics are in effect for the collection types that underlie the associated `IDictionary`, `ISet`, and `NameValueCollection` implementation types that the container uses internally.

### Null and empty values {#objects-null-values}

Spring treats empty arguments for properties and the like as empty Strings. The following XML-based configuration meta data snippet sets the email property to the empty String value ("")

```xml
<object type="Examples.ExampleObject, ExamplesLibrary">
  <property name="email" value=""/>
</object>
```

This results in the email property being set to the empty string value (`""`), in much the same way as can be seen in the following snippet of C# code

```csharp
exampleObject.Email = "";
```

The `<null>` element is used to handle `null` values. For example:

```xml
<object type="Examples.ExampleObject, ExamplesLibrary">
  <property name="email"><null/></property>
</object>
```

This results in the email property being set to `null`, again in much the same way as can be seen in the following snippet of C# code:

```csharp
exampleObject.Email = null;
```

### Setting indexer properties

An indexer lets you set and get values from a collection using a familiar bracket `[]` notation. Spring's XML configuration supports the setting of indexer properties. Overloaded indexers as well as multi-parameter indexers are also supported. The property expression parser described in [Expression Evaluation](../expressions/index.md) is used to perform the type conversion of the indexer name argument from a string in the XML file to a matching target type. As an example consider the following class

```csharp
public class Person
{
    private IList favoriteNames = new ArrayList();

    private IDictionary properties = new Hashtable();

    public Person()
    {
        favoriteNames.Add("p1");
        favoriteNames.Add("p2");
    }

    public string this[int index]
    {
        get { return (string) favoriteNames[index]; }
        set { favoriteNames[index] = value; }
    }

    public string this[string keyName]
    {
        get { return (string) properties[keyName]; }
        set { properties.Add(keyName, value); }
    }
}
```

The XML configuration snippet to populate this object with data is shown below

```xml
<object id="person" type="Test.Objects.Person, Test.Objects">
    <property name="[0]" value="Master Shake"/>
    <property name="['one']" value="uno"/>
</object>
```

:::note

The use of the property expression parser in Release 1.0.2 changed how you configure indexer properties. The following section describes this usage.

The older style configuration uses the following syntax

```xml
<object id="objectWithIndexer" type="Spring.Objects.TestObject, Spring.Core.Tests">
    <property name="Item[0]" value="my string value"/>
</object>
```

You can also change the name used to identify the indexer by adorning your indexer method declaration with the attribute `[IndexerName("MyItemName")]`. You would then use the string `MyItemName[0]` to configure the first element of that indexer.

There are some limitations to be aware in the older indexer configuration. The indexer can only be of a single parameter that is convertible from a string to the indexer parameter type. Also, multiple indexers are not supported. You can get around that last limitation currently if you use the IndexerName attribute.

:::

### Value and ref shortcut forms {#objects-shortcutforms}

Spring XML used to be even more verbose. What is now popular usage is actually the shortcut from of the original way to specify values and references.

There are also some shortcut forms that are less verbose than using the full `value` and `ref` elements. The `property`, `constructor-arg`, and `entry` elements all support a `value` attribute which may be used instead of embedding a full `value` element. Therefore, the following:

```xml
<property name="myProperty">
      <value>hello</value>
</property>

<constructor-arg>
  <value>hello</value>
</constructor-arg>

<entry key="myKey">
  <value>hello</value>
</entry>
```

are equivalent to:

```xml
<property name="myProperty" value="hello"/>

<constructor-arg value="hello"/>

<entry key="myKey" value="hello"/>
```

In general, when typing definitions by hand, you will probably prefer to use the less verbose shortcut form.

The `property` and `constructor-arg` elements support a similar shortcut `ref` attribute which may be used instead of a full nested `ref` element. Therefore, the following...

```xml
<property name="myProperty">
  <ref object="anotherObject"/>
</property>

<constructor-arg index="0">
  <ref object="anotherObject"/>
</constructor-arg>
```

is equivalent to...

```xml
<property name="myProperty" ref="anotherObject"/>

<constructor-arg index="0" ref="anotherObject"/>
```

:::note

The shortcut form is equivalent to a `<ref object="xxx">` element; there is no shortcut for either the `<ref local="xxx">` or `<ref parent="xxx">` elements. For a local or parent `ref`, you must still use the long form.

:::

Finally, the entry element allows a shortcut form the specify the key and/or value of a dictionary, in the form of key/key-ref and value/value-ref attributes. Therefore, the following

```xml
<entry>
  <key>
     <ref object="MyKeyObject"/>
  </key>
  <ref object="MyValueObject"/>
</entry>
```

Is equivalent to:

```xml
<entry key-ref="MyKeyObject" value-ref="MyValueObject"/>
```

As mentioned previously, the equivalence is to `<ref object="xxx">` and not the local or parent forms of object references.

### Compound property names and Spring expression references {#objects-referencing-compound-properties}

You can use compound or nested property names when you set object properties. Property names are interpreted using the [Spring Expression Language](../expressions/index.md) (SpEL) and therefore can leverage its many features to set property names. For example, in this object definition a simple nested property name is configured

```xml
<object id="foo" type="Spring.Foo, Spring.Foo">
  <property name="bar.baz.name" value="Bingo"/>
</object>
```

As an example of some alternative ways to declare the property name, you can use SpEL's support for indexers to configure a Dictionary key value pair as an alternative to the nested `<dictionary>` element. More importantly, you can use the 'expression' element to refer to a Spring expression as the value of the property. Simple examples of this are shown below

```xml
<property name="minValue" expression="int.MinValue" />

<property name="weekFromToday" expression="DateTime.Today + 7"/>
```

Using SpEL's support for method evaluation, you can easily call static method on various helper classes in your XML configuraiton.

## Declarative Event Listener Registration

In C# events are built right into the language thanks to the `event` keyword. Under the scenes, events are essentially a shorthand notation for delegates with some additional guidelines as to what the parameters to an event handler method should be (i.e. a sender `System.Object` and an `System.EventArgs` object).

```csharp
public class EventSource
public event EventHandler Click;
```

In use, .NET events are combined with one or more event handler methods. Each handler method is programmatically added, or removed, from the event and corresponds to an object's method that should be invoked when a particular event occurs. When more than one handler method is added to an event, then each of the registered methods will be invoked in turn when an event occurs.

```csharp
TestObject source = new TestObject();
TestEventHandler eventListener1 = new TestEventHandler();
TestEventHandler eventListener2 = new TestEventHandler();

source.Click += eventListener1.HandleEvent; // Adding the first event handler method to the event
source.Click += eventListener2.HandleEvent; // Adding a second event handler method to the event

source.OnClick(); // First eventListener1.HandleEvent is invoked, then eventListener2.HandleEvent
```

When OnClick() is invoked, the event is fired.

```csharp
public void OnClick()
{
   if (Click != null)
   {
      Click(this, EventArgs.Empty); // Fire the event off to the registered handler methods
   }
}
```

One of the not so nice things about using events is that, without employing late binding, you declare the objects that are registered with a particular event programmatically. Spring .NET offers a way to declaratively register your handler methods with particular events using the `<listener>` element inside your `<object>` elements.

### Declarative event handlers

Rather than having to specifically declare in your code that you are adding a method to be invoked on an event, using the `<listener>` element you can register a plain object's methods with the corresponding event declaratively in your application configuration.

Using the `listener` element you can:

- [Configure a method to be invoked when an event is fired.](#objects-simple-event-configuration)
- [Register a collection of handler methods based on a regular expression.](#objects-handler-reg-ex-configuration)
- [Register a handler method against an event name that contains a regular expression.](#objects-event-name-reg-ex-configuration)

### Configuring a method to be invoked when an event is fired {#objects-simple-event-configuration}

The same event registration in the example above can be achieved using configuration using the `<listener>` element.

```xml
<object id="eventListener1" type="SpringdotNETEventsExample.TestEventHandler, SpringdotNETEventsExample">
   <!-- wired up to an event exposed on an instance -->
   <listener event="Click" method="HandleEvent">
      <ref object="source"/>
   </listener>
</object>

<object id="eventListener2" type="SpringdotNETEventsExample.TestEventHandler, SpringdotNETEventsExample">
   <!-- wired up to an event exposed on an instance -->
   <listener event="Click" method="HandleEvent">
      <ref object="source"/>
   </listener>
</object>
```

In this case the two different objects will have their `HandleEvent` method invoked, as indicated explicitly using the `method` attribute, when a `Click` event, as specified by the `event` attribute, is triggered on the object referred to by the `ref` element.

### Registering a collection of handler methods based on a regular expression {#objects-handler-reg-ex-configuration}

Regular expressions can be employed to wire up more than one handler method to an object that contains one or more events.

```xml
<object id="eventListener" type="SpringdotNETEventsExample.TestEventHandler, SpringdotNETEventsExample">
   <listener method="Handle.+">
      <ref object="source"/>
   </listener>
</object>
```

Here all the `eventListener`'s handler methods that begin with 'Handle', and that have the corresponding two parameters of a `System.Object` and a `System.EventArgs`, will be registered against all events exposed by the `source` object.

You can also use the name of the event in regular expression to filter your handler methods based on the type of event triggered.

```xml
<object id="eventListener" type="SpringdotNETEventsExample.TestEventHandler, SpringdotNETEventsExample">
   <!-- For the Click event, the HandleClick handler method will be invoked. -->
   <listener method="Handle${event}">
      <ref object="source"/>
   </listener>
</object>
```

### Registering a handler method against an event name that contains a regular expression {#objects-event-name-reg-ex-configuration}

Finally, you can register an object's handler methods against a selection of events, filtering based on their name using a regular expression.

```xml
<object id="eventListener" type="SpringdotNETEventsExample.TestEventHandler, SpringdotNETEventsExample">
   <listener method="HandleEvent" event="Cl.+">
      <ref object="source"/>
   </listener>
</object>
```

In this example the `eventListener`'s `HandleEvent` handler method will be invoked for any event that begins with 'Cl'.

## Using `depends-on` {#objects-factory-dependson}

If an object is a dependency of another that usually means that one object is set as a property of another. Typically you accomplish this with the `<ref/>` element in XML-based configuration meta data. However, sometimes dependencies between objects are less direct; for example, a static initializer in a class needs to be triggered, such as device driver registration. The `depends-on` attribute can explicitly force one or more objects to be initialized before the object using this element is initialized. The following example uses the `depends-on` attribute to express a dependency on a single object:

```xml
<object id="objectOne" type="Examples.ExampleObject, ExamplesLibrary" depends-on="manager">
  <property name="manager" ref="manager"/>
</object>

<object id="manager" type="Examples.ManagerObject, ExamplesLibrary"/>
```

To express a dependency on multiple objects, supply a list of object names as the value of the '`depends-on`' attribute, with commas, whitespace and semicolons used as valid delimiters:

```xml
<object id="objectOne" type="Examples.ExampleObject, ExamplesLibrary" depends-on="manager,accountDao">
  <property name="manager" ref="manager" />
</object>

<object id="manager" type="Examples.ManagerObject, ExamplesLibrary" />
<object id="accountDao" type="Examples.AdoAccountDao, ExamplesLibrary" />
```

:::note

The `depends-on` attribute in the object definition can specify both an initialization time dependency and, in the case of a singleton object only, a corresponding destroy time dependency. Dependent objects that define a `depends-on` relationship with a given object are destroyed first, prior to the given object itself being destroyed. Thus `depends-on` can also control shutdown order.

:::

## Lazily-initialized objects

By default, `IApplicationContext` implementations eagerly pre-instantiate all singleton objects as part of the initialization process. Generally this pre-instantiation is desirable, because errors in configuration or the surrounding environment are discovered immediately, as opposed to hours or even days later. When this behavior is not desirable, you can prevent pre-instantiation of a singleton object by marking the object definition as lazy-initialized. A lazy-initialized object tells the IoC container to create an object instance when it is first requested, rather than at startup.

In XML, this behavior is controlled by the `'lazy-init'` attribute on the `<object/>` element; for example:

```xml
<object id="lazy" type="MyCompany.ExpensiveToCreateObject, MyApp" lazy-init="true"/>

<object name="not.lazy" type="MyCompany.AnotherObject, MyApp"/>
```

When the preceding configuration is consumed by an `IApplicationContext`, the object named `lazy` is not eagerly pre-instantiated when the `IApplicationContext` is starting up, whereas the `not.lazy` object is eagerly pre-instantiated.

However, when a lazy-initialized object is a dependency of a singleton object that is *not* `lazy-initialized`, the `IApplicationContext` creates the lazy-initialized object at startup, because it must satisfy the singleton's dependencies. The lazy-initialized object is injected into a singleton object elsewhere that is not lazy-initialized.

You can also control lazy-initialization at the container level by using the `default-lazy-init` attribute on the `<objects/>` element; for example:

```xml
<objects default-lazy-init="true">
  <!-- no objects will be pre-instantiated... -->
</objects>
```

## Autowiring collaborators {#objects-factory-autowire}

The Spring container is able to autowire relationships between collaborating objects. This means that it is possible to automatically let Spring resolve collaborators (other objects) for your object by inspecting the contents of the IoC container.. The autowiring functionality has five modes. Autowiring is specified per object and can thus be enabled for some object, while other objects will not be autowired. Using autowiring, it is possible to reduce or eliminate the need to specify properties or constructor arguments, thus saving a significant amount of typing. When using XML-based configuration meta data, the autowire mode for an object definition is specified by using the autowire attribute of the \<object/> element. The following values are allowed:

**Autowiring modes**

| Mode | Explanation |
| --- | --- |
| no | No autowiring at all. This is the default value and you are encouraged not to change this for large applications, since specifying your collaborators explicitly gives you a feeling for what you're actually doing (always a bonus) and is a great way of somewhat documenting the structure of your system. |
| byName | This option will inspect the objects within the container, and look for an object named exactly the same as the property which needs to be autowired. For example, if you have an object definition that is set to autowire by name, and it contains a `Master` property, Spring.NET will look for an object definition named `Master`, and use it as the value of the `Master` property on your object definition. |
| byType | This option gives you the ability to resolve collaborators by type instead of by name. Supposing you have an `IObjectDefinition` with a collaborator typed `SqlConnection`, Spring.NET will search the entire object factory for an object definition of type `SqlConnection` and use it as the collaborator. *If 0 (zero) or more than 1 (one) object definitions of the desired type exist in the container, a failure will be reported and you won't be able to use autowiring for that specific object.* |
| constructor | This is analogous to *byType*, but applies to constructor arguments. If there isn't exactly one object of the constructor argument type in the object factory, a fatal error is raised. |
| autodetect | Chooses *constructor* or *byType* through introspection of the object class. If a default constructor is found, *byType* gets applied. |

Note that explicit dependencies in property and constructor-arg settings always override autowiring. Please also note that it is not currently possible to autowire so-called simple properties such as primitives, Strings, and Types (and arrays of such simple properties). (This is by-design and should be considered a feature.) When using either the byType or constructor autowiring mode, it is possible to wire arrays and typed-collections. In such cases all autowire candidates within the container that match the expected type will be provided to satisfy the dependency. Strongly-typed IDictionaries can even be autowired if the expected key type is string. An autowired IDictionary values will consist of all object instances that match the expected type, and the IDictionary's keys will contain the corresponding object names.

Autowire behavior can be combined with dependency checking, which will be performed after all autowiring has been completed. It is important to understand the various advantages and disadvantages of autowiring. Some advantages of autowiring include:

- Autowiring can significantly reduce the volume of configuration required. However, mechanisms such as the use of a object template (discussed elsewhere in this chapter) are also valuable in this regard.
- Autowiring can cause configuration to keep itself up to date as your objects evolve. For example, if you need to add an additional dependency to a class, that dependency can be satisfied automatically without the need to modify configuration. Thus there may be a strong case for autowiring during development, without ruling out the option of switching to explicit wiring when the code base becomes more stable.

Some disadvantages of autowiring:

- Autowiring is more magical than explicit wiring. Although, as noted in the above table, Spring is careful to avoid guessing in case of ambiguity which might have unexpected results, the relationships between your Spring-managed objects are no longer documented explicitly.
- Wiring information may not be available to tools that may generate documentation from a Spring container.

Another issue to consider when autowiring by type is that multiple object definitions within the container may match the type specified by the setter method or constructor argument to be autowired. For arrays, collections, or IDictionary, this is not necessarily a problem. However for dependencies that expect a single value, this ambiguity will not be arbitrarily resolved. Instead, if no unique object definition is available, an Exception will be thrown.

In the latter scenario, you have several options:

- Abandon auto wiring in favour of explicit wiring.
- Avoid auto wiring for an object definition by setting its autowire-candidate attributes to false as described in the next section.
- Designate a single object definition as the primary candidate by setting the primary attribute of its \<object/> element to true.
- Implement the more fine-grained control available with attribute-based configuration.

When deciding whether to use auto wiring, there is no wrong or right answer in all cases. A degree of consistency across a project is best though; for example, if auto wiring is not used in general, it might be confusing for developers to use it just to wire one or two object definitions.

### Excluding an object from auto wiring

On a per-object basis, you can exclude an object from auto wiring. In Spring's XML format, set the `autowire-candidate` attribute of the `<object/>` element to `false`; the container makes that specific object definition unavailable to the auto wiring infrastructure (including attribute style configurations such as `[Autowired]`).

You can also limit auto wire candidates based on pattern-matching against object names. The top-level `<objects/>` element accepts one or more patterns within its `default-autowire-candidates` attribute. For example, to limit auto wire candidate status to any object whose name ends with *Repository*, provide a value of *\*Repository*. To provide multiple patterns, define them in a comma-separated list. An explicit value of `true` or `false` for a object definitions `autowire-candidate` attribute always takes precedence, and for such objects, the pattern matching rules do not apply.

These techniques are useful for objects that you never want to be injected into other objects by auto wiring. It does not mean that an excluded object cannot itself be configured using auto wiring. Rather, the object itself is not a candidate for auto wiring other objects.

### Using \[Autowire] Attribute for fine-grained control

The `[Autowire]` attribute in the `Spring.Objects.Factory.Attributes` namespace can be used to mark a variable, property or method for automatically wiring by injection. It works similar to the auto wire configuration described in the paragraph above with a *byType* setting, except that you can define variables, properties or methods specifically that you want to autowire. In a latter paragraph you will see how you can even further define the object or value to inject.

To get the `[Autowire]` attribute working you need to add the auto wire post processor into your spring configuration file.

```xml
<object type="Spring.Objects.Factory.Attributes.RequiredAttributeObjectPostProcessor, Spring.Core"/>
```

To use the auto wire attribute on a variable, it can be private or public. The following code shows how to use the attribute. The post processor will try to find a registered object that is from the requested type. If more than one registered objects are found from that type you will get an `ObjectCreationException`. To prevent or control this situation you can use the `primary` attribute in the `<object>` definition, later you will see an example for this situation.

```csharp
public class SomeObject
{
    ...

    [Autowired]
    private IFoo hello;

    [Autowired]
    public IFoo Hello { get; set; }

    ...
}
```

You can also use the auto wire attribute to inject into methods. In this case all parameters are looked up and found objects of the requested type injected into the method parameters. You are not restricted to a single method parameter.

```csharp
public class SomeObject
{
    public IFoo hello;

    [Autowired]
    private void Prepare(IFoo hello)
    {
       this.hello = hello;
    }
}
```

If you have several objects defined from the same type you can make the following change to the `<object>` definition and define one of the objects as `primary`. In case the container will find several objects from a requested type but will check if there is a `primary` object and if true will use this object instead. The container will *not* throw a `ObjectCreationException`. If the container finds more than one objects for the requested type as `primary`, the container will throw a `ObjectCreationException`.

```xml
<object id="HelloFoo" type="Spring.Objects.Factory.Attributes.ByType.HelloFoo, Spring.Core.Tests"
        primary="true"/>
```

You can also use the auto wire attribute for injection in to a List\<T>, ISet\<T> or Dictionary\<string, T> type. In this case the container looks up for the requested type defined in the generic part of the definition and will create a List\<T>, HashedSet\<T> or Dictionary\<string, T> with all found objects injected. For the dictionary type the key is the registered name of the object.

```csharp
public class AutowireLists
{
    [Autowired]
    public IList<IFoo> foosList;

    [Autowired]
    public Spring.Collections.Generic.ISet<IFoo> foosSet;

    [Autowired]
    public IDictionary<string, IFoo> foosDictionary;
}
```

By default all found autowired objects are treated as required. This means if the container can't find an registered object of the requested type it will throw on `ObjectCreationException`. For this situation you can use the `Required` property of the `[Autowire]` attribute to mark an object as not required and therefore will not throw an `ObjectCreationException`.

```csharp
public class AutowirePropertyNotRequired
{
   [Autowired(Required = false)]
   public IFoo Hello { get; set; }
}
```

The `[Autowire]` attribute is also processed in the case of an inheritent class that has variables, properties or methods annotated with the `[Autowire]` attribute. The order of the processing is that all inheritent classes are processed before the actual class is processed.

### Using \[Value] attribute for fine grained auto wiring injection

The `[Autowire]` attribute is wiring *byType* and therefore not fine-grained enough for some situations. You can also not inject values from loaded PropertyPlaceHolder files. For these cases you can use the `[Value]` attribute instead and this allows the following situations:

Inject an object by their Id:

```csharp
public class AutowireViaValue
{
   [Value("@(CiaoFoo)")]
   public IFoo ciao;
}
```

This works on private variables and also on properties.

You can also use this scenario for auto wiring with a method:

```csharp
public class AutowireMethodWithValue
{
    public IFoo ciao;

    [Autowired]
    private void Prepare([Value("@(CiaoFoo)")] IFoo ciao)
    {
       this.ciao = ciao;
    }
}
```

You can also use the \[Value] attribute to access properties from a PropertyPlaceHolder configuration:

```csharp
public class AutowirePropertyPlaceHolder
{
    [Value("${greeting}")]
    public string greeting;
}
```

Basically you can use the full Spring Expression Language, here we only showed these two examples of how you could use the `[Value]` attribute.

### Using the plain \[Qualifier] attribute to fine-grain the auto wiring finding process

The `[Qualifier]` attribute allows you to define a qualification property on top of giving the object a name. This can be used for defining several objects from the same type and inject different values, later via auto wiring you can refer to this definition property. Here an example. First we create our basic object.

```csharp
public interface IFoo
{
   string Say();
}

public class SayFoo : IFoo
{
   private string _message;

   public string Say()
   {
      return "hello";
   }
}
```

Now we define our objects within our spring configuration file. We create tow object that use the same base object type but we inject different values. If we you use the `[Autowire]` we would get an `ObjectCreationException` because we two objects of the same type and most likely we would not got the object we wanted.

```xml
<object id="HelloFoo" type="Spring.Objects.Factory.Attributes.ByType.SayFoo, Spring.Core.Tests">
   <qualifier value="hello" />
   <property name="_message" value="Hello" />
</object>

<object id="CiaoFoo" type="Spring.Objects.Factory.Attributes.ByType.SayFoo, Spring.Core.Tests">
   <qualifier value="ciao" />
   <property name="_message" value="Hello" />
</object>
```

With the `<qualifier>` element in our object definition we provided further information that we can use during the auto wire process. See the code below and how to use the `[Qualifier]` attribute to inject the object we want without getting a `ObjectCreationException`.

```csharp
public class AutowireQithQualifier
{
   [Autowired]
   [Qualifier("ciao")]
   public IFoo Ciao { get; set; }
}
```

### Using a inherited \[Qualifier] attribute with meta properties

The inherited `QualifierAttribute` class allows you to define an object by more properties than a single qualifier value. You can define objects by fine grained, own defined, properties within a attribute. The first thing you need to do is to create a new attribute derived from `QualifierAttribute` and define your properties.

```csharp
public class DialectAttribute : QualifierAttribute
{
   private string _language = "";
   public string Language { get { return _language; } set { _language = value; } }
}
```

The next step is to define your objects and the meta information attached to them. The attributes you define within the `<qualifier>` element are the same as your peroperties in your created attribute.

```xml
<object id="HelloFoo" type="Spring.Objects.Factory.Attributes.ByType.SayFoo, Spring.Core.Tests">
   <qualifier type="Spring.Objects.Factory.Attributes.ByQualifierAttribute.DialectAttribute">
      <attribute key="Language" value="English" />
   </qualifier>
   <property name="_message" value="Hello" />
</object>

<object id="CiaoFoo" type="Spring.Objects.Factory.Attributes.ByType.SayFoo, Spring.Core.Tests">
   <qualifier type="Spring.Objects.Factory.Attributrf4res.ByQualifierAttribute.DialectAttribute">
      <attribute key="Language" value="Italian" />
   </qualifier>
   <property name="_message" value="Ciao" />
</object>
```

Now you have defined your objects with new meta information. To use this meta information within the auto wiring process you need to add your created attribute as additional attribute to the \[Autowire] attributes in your code. The properties you use within the added attribute will be matched with all registered objects. If they properties are matching the object is used for injection. If more then one object is found in the matching process and no object is defined as `primary` a `ObjectCreationException` is thrown.

```csharp
public class AutowireByMetaInformation
{
    [Autowired]
    [Dialect(Language = "Italian")]
    public IFoo ciao;
}
```

## Checking for dependencies {#objects-factory-dependencies}

The Spring IoC container can check for unresolved dependencies of an object deployed into the container. When enabling checking for unresolved dependencies all properties of the object must have an explicit values set for them in the object definition or have their values set via auto wiring.

This feature useful when you want to ensure that all properties (or all properties of a certain type) are set on an object. An object often has default values for many properties, or some properties do not apply to all usage scenarios, so this feature is of limited use. You can enable dependency checking per object, just as with the auto wiring functionality. The default is not *not* check dependencies. In XML-based configuration meta data, you specify dependency checking via the `dependency-check` attribute in an object definition, which may have the following values.

**Dependency checking modes**

| Mode | Explanation |
| --- | --- |
| none | (Default) No dependency checking. Properties of the object which have no value specified for them are simply not set. |
| simple | Dependency checking for primitive types and collections (everything except collaborators). |
| object | Dependency checking for collaborators only. |
| all | Dependency checking for collaborators, primitive types and collections. |

## Method injection {#objects-method-injection}

In most application scenarios, most object in the container are singletons. When a singleton object needs to collaborate with another singleton object, or a non-singleton object needs to collaborate with another non-singleton object, you typically handle the dependency by defining one object as a property of the other. A problem arises when the object lifecycles are different. Suppose singleton object A needs to use a non-singleton (prototype) object B, perhaps on each method invocation on A. The container only creates the singleton object A once, and thus only gets one opportunity to set the properties. The container cannot provide object A with a new instance of object B every time one is needed.

A solution is to forego some inversion of control. You can [make object A aware of the container](object-lifecycle.md#objects-factory-aware) by implementing the `IApplicationContextAware` interface, and by [making a GetObject("B") call to the container](container-overview.md#objects-factory-client) ask for (a typically new) object B every time it needs it. Find below an example of this approach

```csharp
using System.Collections;
using Spring.Objects.Factory;

namespace Fiona.Apple
{
    public class CommandManager : IObjectFactoryAware
    {
        private IObjectFactory objectFactory;

        public object Process(IDictionary commandState)
        {
            // grab a new instance of the appropriate Command
            Command command = CreateCommand();
            // set the state on the (hopefully brand new) Command instance
            command.State = commandState;
            return command.Execute();
        }

        // the Command returned here could be an implementation that executes asynchronously, or whatever
        protected Command CreateCommand()
        {
            return (Command) objectFactory.GetObject("command");  // notice the Spring API dependency
        }

        public IObjectFactory ObjectFactory
        {
            set { objectFactory = value; }
        }
    }
}
```

The preceding is not desirable, because the business code is aware of and coupled to the Spring Framework. Method Injection, a somewhat advanced feature of the Spring IoC container, allows this use case to be handled in a clean fashion.

### Lookup Method Injection {#objects-method-injection-lookup}

Lookup method injection is the ability of the container to override methods on *container managed objects*, to return the result of looking up another named object in the container. The lookup typically involves a prototype object as in the scenario described in the preceding section. The Spring framework implements this method injection by a dynamically generating a subclass overriding the method using the classes in the `System.Reflection.Emit` namespace.

:::note

You can read more about the motivation for Method Injection in [this blog entry](https://web.archive.org/web/20060615100208/http://blog.springframework.com/rod/?p=1).

:::

Looking at the `CommandManager` class in the previous code snippit, you see that the Spring container will dynamically override the implementation of the `CreateCommand()` method. Your `CommandManager` class will not have any Spring dependencies, as can be seen in this reworked example below:

```csharp
using System.Collections;

namespace Fiona.Apple
{
    public abstract class CommandManager
    {

        public object Process(IDictionary commandState)
        {
            Command command = CreateCommand();
            command.State = commandState;
            return command.Execute();
        }

        // okay... but where is the implementation of this method?
        protected abstract Command CreateCommand();
    }
}
```

In the client class containing the method to be injected (the `CommandManager` in this case) the method to be injected requires a signature of the following form:

```xml
<public|protected> [abstract] <return-type> TheMethodName(no-arguments);
```

If the method is `abstract`, the dynamically-generated subclass implements the method. Otherwise, the dynamically-generated subclass overrides the concrete method defined in the original class. Let's look at an example:

```xml
<!-- a stateful object deployed as a prototype (non-singleton) -->
<object id="command" class="Fiona.Apple.AsyncCommand, Fiona" singleton="false">
  <!-- inject dependencies here as required -->
</object>

<!-- commandProcessor uses a statefulCommandHelpder -->
<object id="commandManager" type="Fiona.Apple.CommandManager, Fiona">
  <lookup-method name="CreateCommand" object="command"/>
</object>
```

The object identified as `commandManager` will calls its own method `CreateCommand` whenever it needs a new instance of the `command` object. You must be careful to deploy the `command` object as prototype, if that is actually what is needed. If it is deployed as a [singleton](object-scopes.md#objects-factory-scopes-singleton) the same instance of `singleShotHelper` will be returned each time.

Note that lookup method injection can be combined with Constructor Injection (supplying optional constructor arguments to the object being constructed), and also with Setter Injection (settings properties on the object being constructed).

### Arbitrary method replacement {#objects-method-injection-replacement}

A less commonly useful form of method injection than Lookup Method Injection is the ability to replace arbitrary methods in a managed object with another method implementation.

With XML-based configuration meta data, you can use the `replaced-method` element to replace an existing method implementation with another, for a deployed object. Consider the following class, with a method `ComputeValue`, which we want to override:

```csharp
public class MyValueCalculator {

  public virtual string ComputeValue(string input) {
    // ... some real code
  }

  // ... some other methods
}
```

A class implementing the `Spring.Objects.Factory.Support.IMethodReplacer` interface is needed to provide the new (injected) method definition.

```csharp
/// <summary>
/// Meant to be used to override the existing ComputeValue(string)
/// implementation in MyValueCalculator.
/// </summary>
public class ReplacementComputeValue : IMethodReplacer
{
    public object Implement(object target, MethodInfo method, object[] arguments)
    {
        // get the input value, work with it, and return a computed result...
        string value = (string) arguments[0];
        // compute...
        return result;
    }
}
```

The object definition to deploy the original class and specify the method override would look like this:

```xml
<object id="myValueCalculator" type="Examples.MyValueCalculator, ExampleAssembly">
  <!-- arbitrary method replacement -->
  <replaced-method name="ComputeValue" replacer="replacementComputeValue">
    <arg-type match="String"/>
  </replaced-method>
</object>

<object id="replacementComputeValue" type="Examples.ReplacementComputeValue, ExampleAssembly"/>
```

You can use one or more contained `arg-type` elements within the `replaced-method` element to indicate the method signature of the method being overridden. The signature for the arguments is necessary only if the method is overloaded and multiple variants exist within the class. For convenience, the type string for an argument may be a substring of the fully qualified type name. For example, the following all match `System.String`.

```text
System.String
String
Str
```

Because the number of arguments is often enough to distinguish between each possible choice, this shortcut can save a lot of typing, by allowing you to typ just the shortest string which will match an argument type.

## Setting a reference using the members of other objects and classes. {#objects-advancedproperty-setting}

This section details those configuration scenarios that involve the setting of properties and constructor arguments using the members of other objects and classes. This kind of scenario is quite common, especially when dealing with legacy classes that you cannot (or won't) change to accommodate some of Spring.NET's conventions... consider the case of a class that has a constructor argument that can only be calculated by going to say, a database. The `MethodInvokingFactoryObject` handles exactly this scenario ... it will allow you to inject the result of an arbitrary method invocation into a constructor (as an argument) or as the value of a property setter. Similarly, `PropertyRetrievingFactoryObject` and `FieldRetrievingFactoryObject` allow you to retrieve values from another object's property or field value. These classes implement the `IFactoryObject` interface which indicates to Spring.NET that this object is itself a factory and the factories product, not the factory itself, is what will be associated with the object id. Factory objects are discussed further in [Customizing instantiation logic using `IFactoryObjects`](container-extension-points.md#objects-factory-lifecycle-factoryobject)

### Setting a reference to the value of property.

The `PropertyRetrievingFactoryObject` is an `IFactoryObject` that addresses the scenario of setting one of the properties and / or constructor arguments of an object to the value of a property exposed on another object or class. One can use it to get the value of any **public** property exposed on either an instance or a class (in the case of a property exposed on a class, the property must obviously be static).

In the case of a property exposed on an instance, the target object that a `PropertyRetrievingFactoryObject` will evaluate can be either an object instance specified directly inline or a reference to another arbitrary object. In the case of a static property exposed on a class, the target object will be the class (the .NET `System.Type`) exposing the property.

The result of evaluating the property lookup may then be used in another object definition as a property value or constructor argument. Note that nested properties are supported for both instance and class property lookups. The `IFactoryObject` is discussed more generally in [Customizing instantiation logic using `IFactoryObjects`](container-extension-points.md#objects-factory-lifecycle-factoryobject).

Here's an example where a property path is used against another object instance. In this case, an inner object definition is used and the property path is nested, i.e. spouse.age.

```xml
<object name="person" type="Spring.Objects.TestObject, Spring.Core.Tests">
  <property name="age" value="20"/>
  <property name="spouse">
    <object type="Spring.Objects.TestObject, Spring.Core.Tests">
      <property name="age" value="21"/>
    </object>
  </property>
</object>

// will result in 21, which is the value of property 'spouse.age' of object 'person'
<object name="theAge" type="Spring.Objects.Factory.Config.PropertyRetrievingFactoryObject, Spring.Core">
  <property name="TargetObject" ref="person"/>
  <property name="TargetProperty" value="spouse.age"/>
</object>
```

An example of using a `PropertyRetrievingFactoryObject` to evaluate a `static` property is shown below.

```xml
<object id="cultureAware"
        type="Spring.Objects.Factory.Xml.XmlObjectFactoryTests+MyTestObject, Spring.Core.Tests">
  <property name="culture" ref="cultureFactory"/>
</object>

<object id="cultureFactory"
        type="Spring.Objects.Factory.Config.PropertyRetrievingFactoryObject, Spring.Core">
  <property name="StaticProperty">
      <value>System.Globalization.CultureInfo.CurrentUICulture, Mscorlib</value>
  </property>
</object>
```

Similarly, an example showing the use of an instance property is shown below.

```xml
<object id="instancePropertyCultureAware"
        type="Spring.Objects.Factory.Xml.XmlObjectFactoryTests+MyTestObject, Spring.Core.Tests">
  <property name="Culture" ref="instancePropertyCultureFactory"/>
</object>

<object id="instancePropertyCultureFactory"
        type="Spring.Objects.Factory.Config.PropertyRetrievingFactoryObject, Spring.Core">
  <property name="TargetObject" ref="instancePropertyCultureAwareSource"/>
  <property name="TargetProperty" value="MyDefaultCulture"/>
</object>

<object id="instancePropertyCultureAwareSource"
        type="Spring.Objects.Factory.Xml.XmlObjectFactoryTests+MyTestObject, Spring.Core.Tests"/>
```

### Setting a reference to the value of field.

The `FieldRetrievingFactoryObject` class addresses much the same area of concern as the `PropertyRetrievingFactoryObject` described in the previous section. However, as its name might suggest, the `FieldRetrievingFactoryObject` class is concerned with looking up the value of a **public** field exposed on either an instance or a class (and similarly, in the case of a field exposed on a class, the field must obviously be static).

The following example demonstrates using a `FieldRetrievingFactoryObject` to look up the value of a (public, static) field exposed on a class

```xml
<object id="withTypesField"
        type="Spring.Objects.Factory.Xml.XmlObjectFactoryTests+MyTestObject, Spring.Core.Tests">
  <property name="Types" ref="emptyTypesFactory"/>
</object>

<object id="emptyTypesFactory"
        type="Spring.Objects.Factory.Config.FieldRetrievingFactoryObject, Spring.Core">
  <property name="TargetType" value="System.Type, Mscorlib"/>
    <property name="TargetField" value="EmPTytypeS"/>
</object>
```

The example in the next section demonstrates the look up of a (public) field exposed on an object instance.

```xml
<object id="instanceCultureAware"
        type="Spring.Objects.Factory.Xml.XmlObjectFactoryTests+MyTestObject, Spring.Core.Tests">
  <property name="Culture" ref="instanceCultureFactory"/>
</object>

<object id="instanceCultureFactory"
  type="Spring.Objects.Factory.Config.FieldRetrievingFactoryObject, Spring.Core">
  <property name="TargetObject" ref="instanceCultureAwareSource"/>
  <property name="TargetField" value="Default"/>
</object>

<object id="instanceCultureAwareSource"
         type="Spring.Objects.Factory.Xml.XmlObjectFactoryTests+MyTestObject, Spring.Core.Tests"/>
```

### Setting a property or constructor argument to the return value of a method invocation. {#objects-methodfactory}

The `MethodInvokingFactoryObject` rounds out the trio of classes that permit the setting of properties and constructor arguments using the members of other objects and classes. Whereas the `PropertyRetrievingFactoryObject` and `FieldRetrievingFactoryObject` classes dealt with simply looking up and returning the value of property or field on an object or class, the `MethodInvokingFactoryObject` allows one to set a constructor or property to the return value of an arbitrary method invocation,

The `MethodInvokingFactoryObject` class handles both the case of invoking an (instance) method on another object in the container, and the case of a static method call on an arbitrary class. Additionally, it is sometimes necessary to invoke a method just to perform some sort of initialization.... while the mechanisms for handling object initialization have yet to be introduced (see [IInitializingObject / `init-method`](object-lifecycle.md#objects-factory-lifecycle-initializingobject)), these mechanisms do not permit any arguments to be passed to any initialization method, and are confined to invoking an initialization method on the object that has just been instantiated by the container. The `MethodInvokingFactoryObject` allows one to invoke pretty much **any** method on any object (or class in the case of a static method).

The following example (in an XML based `IObjectFactory` definition) uses the `MethodInvokingFactoryObject` class to force a call to a static factory method prior to the instantiation of the object...

```xml
<object id="force-init"
  type="Spring.Objects.Factory.Config.MethodInvokingFactoryObject, Spring.Core">
  <property name="StaticMethod">
    <value>ExampleNamespace.ExampleInitializerClass.Initialize</value>
  </property>
</object>
<object id="myService" depends-on="force-init"/>
```

Note that the definition for the `myService` object has used the `depends-on` attribute to refer to the `force-init` object, which will force the initialization of the `force-init` object first (and thus the calling of its configured `StaticMethod` static initializer method, when `myService` is first initialized. Please note that in order to effect this initialization, the `MethodInvokingFactoryObject` object **must** be operating in `singleton` mode (the default.. see the next paragraph).

Note that since this class is expected to be used primarily for accessing factory methods, this factory defaults to operating in `singleton` mode. As such, as soon as all of the properties for a `MethodInvokingFactoryObject` object have been set, and if the `MethodInvokingFactoryObject` object is still in `singleton` mode, the method will be invoked immediately and the return value cached for later access. The first request by the container for the factory to produce an object will cause the factory to return the cached return value for the current request (and all subsequent requests). The `IsSingleton` property may be set to false, to cause this factory to invoke the target method each time it is asked for an object (in this case there is obviously no caching of the return value).

A static target method may be specified by setting the `targetMethod` property to a string representing the static method name, with `TargetType` specifying the `Type` that the static method is defined on. Alternatively, a target instance method may be specified, by setting the `TargetObject` property to the name of another Spring.NET managed object definition (the target object), and the `TargetMethod` property to the name of the method to call on that target object.

Arguments for the method invocation may be specified in two ways (or even a mixture of both)... the first involves setting the `Arguments` property to the list of arguments for the method that is to be invoked. Note that the ordering of these arguments is significant... the order of the values passed to the `Arguments` property must be the same as the order of the arguments defined on the method signature, including the argument `Type`. This is shown in the example below

```xml
<object id="myObject" type="Spring.Objects.Factory.Config.MethodInvokingFactoryObject, Spring.Core">
  <property name="TargetType" value="Whatever.MyClassFactory, MyAssembly"/>
  <property name="TargetMethod" value="GetInstance"/>

  <!-- the ordering of arguments is significant -->
  <property name="Arguments">
    <list>
      <value>1st</value>
      <value>2nd</value>
      <value>and 3rd arguments</value>
      <!-- automatic Type-conversion will be performed prior to invoking the method -->
    </list>
  </property>
</object>
```

The second way involves passing an arguments dictionary to the `NamedArguments` property... this dictionary maps argument names (`String`s) to argument values (any object). The argument names are not case-sensitive, and order is (obviously) not significant (since dictionaries by definition do not have an order). This is shown in the example below

```xml
<object id="myObject" type="Spring.Objects.Factory.Config.MethodInvokingFactoryObject, Spring.Core">
  <property name="TargetObject">
    <object type="Whatever.MyClassFactory, MyAssembly"/>
  </property>
  <property name="TargetMethod" value="Execute"/>

  <!-- the ordering of named arguments is not significant -->
  <property name="NamedArguments">
    <dictionary>
      <entry key="argumentName"><value>1st</value></entry>
      <entry key="finalArgumentName"><value>and 3rd arguments</value></entry>
      <entry key="anotherArgumentName"><value>2nd</value></entry>
    </dictionary>
  </property>
</object>
```

The following example shows how use `MethodInvokingFactoryObject` to call an instance method.

```xml
<object id="myMethodObject" type="Whatever.MyClassFactory, MyAssembly" />

<object id="myObject" type="Spring.Objects.Factory.Config.MethodInvokingFactoryObject, Spring.Core">
  <property name="TargetObject" ref="myMethodObject"/>
  <property name="TargetMethod" value="Execute"/>
</object>
```

The above example could also have been written using an anonymous inner object definition... if the object on which the method is to be invoked is not going to be used outside of the factory object definition, then this is the preferred idiom because it limits the scope of the object on which the method is to be invoked to the surrounding factory object.

Finally, if you want to use `MethodInvokingFactoryObject` in conjunction with a method that has a variable length argument list, then please note that the variable arguments need to be passed (and configured) as a *list*. Let us consider the following method definition that uses the `params` keyword (in C#), and its attendant (XML) configuration...

```csharp
[C#]
public class MyClassFactory
{
    public object CreateObject(Type objectType, params string[] arguments)
    {
        return ... // implementation elided for clarity...
    }
}
```

```xml
<object id="myMethodObject" type="Whatever.MyClassFactory, MyAssembly" />

<object id="paramsMethodObject" type="Spring.Objects.Factory.Config.MethodInvokingFactoryObject, Spring.Core">
  <property name="TargetObject" ref="myMethodObject"/>
  <property name="TargetMethod" value="CreateObject"/>
  <property name="Arguments">
    <list>
      <value>System.String</value>
      <!-- here is the 'params string[] arguments' -->
      <list>
        <value>1st</value>
        <value>2nd</value>
      </list>
    </list>
</object>
```

## Provided IFactoryObject implementations {#objects-objectfactories}

In addition to `PropertyRetrievingFactoryObject`, `MethodInvokingFactoryObject`, and `FieldRetrievingFactoryObject` Spring.NET comes with other useful implementations of the `IFactoryObject` interface. These are discussed below.

### Common logging {#objects-objectfactories-log4net}

The `LogFactoryObject` is useful when you would like to share a Common.Logging log object across a number of classes instead of creating a logging instance per class or class hierarchy. Information on the Common.Logging project can be found [here](http://netcommon.sourceforge.net/). In the example shown below the same logging instance, with a logging category name of "DAOLogger", is used in both the SimpleAccountDao and SimpleProductDao data access objects.

```xml
<objects xmlns="http://www.springframework.net"
         xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
         xsi:schemaLocation="http://www.springframework.net
         http://www.springframework.net/xsd/spring-objects.xsd" >

    <object name="daoLogger" type="Spring.Objects.Factory.Config.LogFactoryObject, Spring.Core">
      <property name="logName" value="DAOLogger"/>
    </object>

    <object name="productDao" type="PropPlayApp.SimpleProductDao, PropPlayApp ">
      <property name="maxResults" value="100"/>
      <property name="dbConnection" ref="myConnection"/>
      <property name="log" ref="daoLogger"/>
    </object>

    <object name="accountDao" type="PropPlayApp.SimpleAccountDao, PropPlayApp ">
      <property name="maxResults" value="100"/>
      <property name="dbConnection" ref="myConnection"/>
      <property name="log" ref="daoLogger"/>
    </object>

    <object name="myConnection" type="System.Data.Odbc.OdbcConnection, System.Data">
      <property name="connectionstring" value="dsn=MyDSN;uid=sa;pwd=myPassword;"/>
    </object>

</objects>
```
