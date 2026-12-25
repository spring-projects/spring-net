---
title: "Object definition inheritance"
description: "Reuse the configuration of one object definition in others."
---

<div id="objects-childobjects"></div>

An object definition can contain a lot of configuration information, including constructor arguments, property values, and container-specific information such as initialization method, static factory method name, and so on. A child object definition inherits configuration data from a parent definition. The child definition can override some values, or add others, as needed. Using parent and child object definitions can save a lot of typing. Effectively, this is a form of templating.

If you work with an IApplicationContext interface programmatically, child object definitions are represented by the `ChildObjectDefinition` class. Most users do not work with them on this level, instead configuring object definitions declaratively in something like the `XmlApplicationContext.` When you use XML-based configuration meta data, you indicate a child object using the parent attribute, specifying the parent object definition as the value of this attribute.

```xml
<object id="inheritedTestObject" type="Spring.Objects.TestObject, Spring.Core.Tests" abstract="true">
  <property name="name" value="parent"/>
  <property name="age" value="1"/>
</object>
<object id="inheritsWithDifferentClass" type="Spring.Objects.DerivedTestObject, Spring.Core.Tests"
  parent="inheritedTestObject" init-method="Initialize">
  <property name="name" value="override"/>
  <!-- age will inherit value of 1 from parent -->
</object>
```

A child object definition uses the object class from the parent definition if none is specified, but can also override it. In the latter case, the child object class must be compatible with the parent, that is, it must accept the parent's property values.

A child object definition inherits constructor argument values, property values and method overrides from the parent, with the option to add new values. Any initialization method, destroy method and/or static factory methods that you specify will override the corresponding parent settings.

The remaining settings are always be taken from the child definition: `depends on`, `autowire mode`, `dependency check`, `singleton`, `lazy init`.

The preceding example explicitly marks the parent object definition as abstract using the `abstract` attribute. If the parent definition does not specify a class, explicitly marking the parent object definition as abstract is required, as follows:

```xml
<object id="inheritedTestObjectWithoutClass" abstract="true">
  <property name="name" value="parent"/>
  <property name="age" value="1"/>
</object>
<object id="inheritsWithClass" type="Spring.Objects.DerivedTestObject, Spring.Core.Tests"
  parent="inheritedTestObjectWithoutClass" init-method="Initialize">
  <property name="name" value="override"/>
  <!-- age will inherit value of 1 from parent -->
</object>
```

The parent object cannot be instantiated on its own since it incomplete, and it is also explicitly marked as abstract. When a definition is abstract like this, it is usable only as a pure template object definition that serves as a parent definition for child definitions. Trying to use such an abstract parent object on its own, by referring to it as a ref property of another object, or doing an explicit `GetObject()` with the parent object id, returns an error. The container's internal `PreInstantiateSingletons` method will completely ignore object definitions that are considered abstract.

:::note

Application contexts pre-instantiate all singletons by default. Therefore it is important (at least for singleton objects) that if you have a (parent) object definition which you intend to use only as a template, and this definition specifies a class, you must make sure to set the *abstract* attribute to *true* , otherwise the application context will actually (attempt to) pre-instantiate the abstract object.

:::
