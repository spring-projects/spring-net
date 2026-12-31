/*
 * Copyright � 2002-2011 the original author or authors.
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *      http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Specialized;
using System.ComponentModel;
using Spring.Collections;
using Spring.Core;
using Spring.Core.TypeConversion;
using Spring.Objects.Factory.Config;
using Spring.Threading;
using Spring.Util;
using System.Threading;
using System.Runtime.Serialization;
using Microsoft.Extensions.Logging;

namespace Spring.Objects.Factory.Support;

/// <summary>
/// Abstract superclass for <see cref="Spring.Objects.Factory.IObjectFactory"/>
/// implementations.
/// </summary>
/// <remarks>
/// <p>
/// This class provides singleton / prototype determination, singleton caching,
/// object definition aliasing, <see cref="Spring.Objects.Factory.IFactoryObject"/>
/// handling, and object definition merging for child object definitions.
/// </p>
/// </remarks>
/// <author>Rod Johnson</author>
/// <author>Juergen Hoeller</author>
/// <author>Rick Evans (.NET)</author>
[Serializable]
public abstract class AbstractObjectFactory : IConfigurableObjectFactory
{
    /// <summary>
    /// Marker object to be temporarily registered in the singleton cache,
    /// while instantiating an object (in order to be able to detect circular references).
    /// </summary>
    private static readonly object CurrentlyInCreation = new object();

    /// <summary>
    /// The <see cref="ILogger"/> instance for this class.
    /// </summary>
    [NonSerialized] protected ILogger log;

    /// <summary>
    /// Cache of singleton objects created by <see cref="IFactoryObject"/>s: FactoryObject name -> product
    /// </summary>
    /// <remarks>
    /// A product of a singleton factory is made and added in a <c>lock</c> on this field. It is read without the lock.
    /// Adding and removing happen in a <c>lock</c> on <see cref="singletonCache"/>, so that no product stays of a
    /// factory that is gone.
    /// </remarks>
    private readonly ConcurrentDictionary<string, object> factoryObjectProductCache;

    // How often a definition has taken the place of another one, or of a singleton. Changed in the lock below, under
    // which merged definitions are also added to their cache, and under which no code of an application runs.
    private volatile int replacedDefinitions;

    private readonly object mergedDefinitionsLock = new object();

    // Singletons whose definition was replaced, or that DestroySingleton was called for, while they were made: not in
    // the cache, destroyed with the factory, each with the definition it was made from. Used in a lock on singletonCache.
    private readonly List<(string Name, object Instance, RootObjectDefinition Definition)> replacedSingletons = new List<(string, object, RootObjectDefinition)>();

    // What the current thread destroys with the definition it was made from, not the current one of its name, and
    // whether what depends on it is destroyed apart from it.
    [ThreadStatic] private static (object Instance, RootObjectDefinition Definition, bool DependantsTaken) t_destroyingWith;

    // the factory of which the current thread destroys a singleton that was left to it, without destructionLock
    [ThreadStatic] private static AbstractObjectFactory t_destroyingWithoutLock;

    // the factory that the current thread disposes
    [ThreadStatic] private static AbstractObjectFactory t_disposing;

    // the factory and the name for which the current thread destroys the singleton of a definition that is gone
    [ThreadStatic] private static (AbstractObjectFactory Factory, string Name) t_replacing;

    /// <summary>
    /// root object definitons: object name --> Root Object Definition
    /// </summary>
    protected ConcurrentDictionary<string, RootObjectDefinition> mergedObjectDefinitions;

    /// <summary>
    /// Whether to cache object metadata or rather reobtain it for every access
    /// </summary>
    private bool cacheObjectMetadata = true;

    /// <summary>
    /// Names of object that have already been created at least once
    /// </summary>
    private readonly ConcurrentDictionary<string, bool> alreadyCreated = new ConcurrentDictionary<string, bool>();

    /// <summary>
    /// Creates a new instance of the
    /// <see cref="Spring.Objects.Factory.Support.AbstractObjectFactory"/> class.
    /// </summary>
    /// <remarks>
    /// <p>
    /// This constructor implicitly creates an
    /// <see cref="Spring.Objects.Factory.Support.AbstractObjectFactory"/>
    /// that treats the names of objects in this factory in a case-sensitive fashion.
    /// </p>
    /// <p>
    /// This is an <see langword="abstract"/> class, and as such exposes no public constructors.
    /// </p>
    /// </remarks>
    protected AbstractObjectFactory()
        : this(true)
    {
    }

    /// <summary>
    /// Creates a new instance of the
    /// <see cref="Spring.Objects.Factory.Support.AbstractObjectFactory"/> class.
    /// </summary>
    /// <remarks>
    /// <p>
    /// This is an <see langword="abstract"/> class, and as such exposes no public constructors.
    /// </p>
    /// </remarks>
    /// <param name="caseSensitive">
    /// <see lang="true"/> if the names of objects in this factory are to be treated in a
    /// case-sensitive fashion.
    /// </param>
    protected AbstractObjectFactory(bool caseSensitive)
    {
        log = LogManager.GetLogger(GetType());
        this.caseSensitive = caseSensitive;

        var comparer = (caseSensitive) ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
        aliasMap = new ConcurrentDictionary<string, string>(comparer);
        mergedObjectDefinitions = new ConcurrentDictionary<string, RootObjectDefinition>(comparer);
        singletonCache = new OrderedDictionary(comparer);
        factoryObjectProductCache = new ConcurrentDictionary<string, object>(comparer);
        singletonSlots = new ConcurrentDictionary<string, SingletonSlot>(comparer);
        singletonsInCreation = new ConcurrentDictionary<string, int>(comparer);
        prototypesInCreation = new LogicalThreadContextSetVariable();
    }

    [OnDeserializing]
    private void OnDeserializing(StreamingContext c)
    {
        log = LogManager.GetLogger(GetType());
    }

    /// <summary>
    /// Creates a new instance of the
    /// <see cref="Spring.Objects.Factory.Support.AbstractObjectFactory"/> class.
    /// </summary>
    /// <remarks>
    /// <p>
    /// This is an <see langword="abstract"/> class, and as such exposes no public constructors.
    /// </p>
    /// </remarks>
    /// <param name="caseSensitive">
    /// <see lang="true"/> if the names of objects in this factory are to be treated in a
    /// case-sensitive fashion.
    /// </param>
    /// <param name="parentFactory">
    /// Any parent object factory; may be <see lang="null"/>.
    /// </param>
    protected AbstractObjectFactory(bool caseSensitive, IObjectFactory parentFactory)
        : this(caseSensitive)
    {
        ParentObjectFactory = parentFactory;
    }

    /// <summary>
    /// Returns, whether this factory treats object names case sensitive or not.
    /// </summary>
    public bool IsCaseSensitive => caseSensitive;

    /// <summary>
    /// Gets the <see cref="ISet"/> of
    /// <see cref="Spring.Objects.Factory.Config.IObjectPostProcessor"/>s
    /// that will be applied to objects created by this factory.
    /// </summary>
    public IReadOnlyList<IObjectPostProcessor> ObjectPostProcessors => objectPostProcessors;

    /// <summary>
    /// Gets the set of classes that will be ignored for autowiring.
    /// </summary>
    /// <remarks>
    /// <p>
    /// The elements of this <see cref="Spring.Collections.ISet"/> are
    /// <see cref="System.Type"/>s.
    /// </p>
    /// </remarks>
    public ISet IgnoredDependencyTypes => ignoreDependencyTypes;

    /// <summary>
    /// Returns, whether this object factory instance contains <see cref="IInstantiationAwareObjectPostProcessor"/> objects.
    /// </summary>
    protected bool HasInstantiationAwareObjectPostProcessors => hasInstantiationAwareObjectPostProcessors;

    /// <summary>
    /// Returns, whether this object factory instance contains <see cref="IDestructionAwareObjectPostProcessor"/> objects.
    /// </summary>
    protected bool HasDestructionAwareObjectPostProcessors => hasDestructionAwareObjectPostProcessors;

    /// <summary>
    /// Check whether this factory's bean creation phase already started,
    /// i.e. whether any bean has been marked as created in the meantime.
    /// </summary>
    protected bool HasObjectCreationStarted => !alreadyCreated.IsEmpty;

    /// <summary>
    /// Return an instance (possibly shared or independent) of the given object name.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This method allows an object factory to be used as a replacement for the
    /// Singleton or Prototype design pattern.
    /// </para>
    /// <para>
    /// Note that callers should retain references to returned objects. There is no
    /// guarantee that this method will be implemented to be efficient. For example,
    /// it may be synchronized, or may need to run an RDBMS query.
    /// </para>
    /// <para>
    /// Will ask the parent factory if the object cannot be found in this factory
    /// instance.
    /// </para>
    /// </remarks>
    /// <param name="name">The name of the object to return.</param>
    /// <param name="arguments">
    /// The arguments to use if creating a prototype using explicit arguments to
    /// a static factory method. If there is no factory method and the
    /// arguments are not null, then match the argument values by type and
    /// call the object's constructor.
    /// </param>
    /// <returns>The instance of the object.</returns>
    /// <exception cref="Spring.Objects.Factory.NoSuchObjectDefinitionException">
    /// If there's no such object definition.
    /// </exception>
    /// <exception cref="Spring.Objects.ObjectsException">
    /// If the object could not be created.
    /// </exception>
    /// <exception cref="Spring.Objects.Factory.ObjectNotOfRequiredTypeException">
    /// If the object is not of the required type.
    /// </exception>
    /// <exception cref="System.ArgumentNullException">
    /// If the supplied <paramref name="name"/> is <see langword="null"/>.
    /// </exception>
    public T GetObject<T>(string name, object[] arguments)
    {
        return (T) GetObject(name, typeof(T), arguments);
    }

    /// <summary>
    /// Return an instance (possibly shared or independent) of the given object name.
    /// </summary>
    /// <param name="name">The name of the object to return.</param>
    /// <param name="requiredType">
    /// The <see cref="System.Type"/> the object may match. Can be an interface or
    /// superclass of the actual class. For example, if the value is the
    /// <see cref="System.Object"/> class, this method will succeed whatever the
    /// class of the returned instance.
    /// </param>
    /// <param name="arguments">
    /// The arguments to use if creating a prototype using explicit arguments to
    /// a <see lang="static"/> factory method. If there is no factory method and the
    /// supplied <paramref name="arguments"/> array is not <see lang="null"/>, then
    /// match the argument values by type and call the object's constructor.
    /// </param>
    /// <returns>The instance of the object.</returns>
    /// <exception cref="Spring.Objects.Factory.NoSuchObjectDefinitionException">
    /// If there's no such object definition.
    /// </exception>
    /// <exception cref="Spring.Objects.ObjectsException">
    /// If the object could not be created.
    /// </exception>
    /// <exception cref="Spring.Objects.Factory.ObjectNotOfRequiredTypeException">
    /// If the object is not of the required type.
    /// </exception>
    /// <exception cref="System.ArgumentNullException">
    /// If the supplied <paramref name="name"/> is <see langword="null"/>.
    /// </exception>
    /// <seealso cref="Spring.Objects.Factory.IObjectFactory.GetObject(string, Type)"/>
    public object GetObject(string name, Type requiredType, object[] arguments)
    {
        return GetObjectInternal(name, requiredType, arguments, false);
    }

    /// <summary>
    /// Apply the property values of the object definition with the supplied
    /// <paramref name="name"/> to the supplied <paramref name="instance"/>.
    /// </summary>
    /// <remarks>
    /// <p>
    /// The object definition can either define a fully self-contained object,
    /// reusing it's property values, or just property values meant to be used
    /// for existing object instances.
    /// </p>
    /// </remarks>
    /// <param name="instance">
    /// The existing object that the property values for the named object will
    /// be applied to.
    /// </param>
    /// <param name="name">
    /// The name of the object definition associated with the property values that are
    /// to be applied.
    /// </param>
    /// <exception cref="Spring.Objects.ObjectsException">
    /// In case of errors.
    /// </exception>
    public virtual void ApplyObjectPropertyValues(object instance, string name)
    {
        // explicit no-op...
    }

    /// <summary>
    /// Apply the property values of the object definition with the supplied
    /// <paramref name="name"/> to the supplied <paramref name="instance"/>.
    /// </summary>
    /// <remarks>
    /// <p>
    /// The object definition can either define a fully self-contained object,
    /// reusing it's property values, or just property values meant to be used
    /// for existing object instances.
    /// </p>
    /// </remarks>
    /// <param name="instance">
    /// The existing object that the property values for the named object will
    /// be applied to.
    /// </param>
    /// <param name="name">
    /// The name of the object definition associated with the property values that are
    /// to be applied.
    /// </param>
    /// <param name="definition">
    /// An object definition that should be used to apply property values.
    /// </param>
    /// <exception cref="Spring.Objects.ObjectsException">
    /// In case of errors.
    /// </exception>
    public virtual void ApplyObjectPropertyValues(object instance, string name, IObjectDefinition definition)
    {
        // explicit no-op...
    }

    //        /// <summary>
    //        /// Create an object instance for the given object definition.
    //        /// </summary>
    //        /// <remarks>
    //        /// <p>
    //        /// The object definition will already have been merged with the parent
    //        /// definition in case of a child definition.
    //        /// </p>
    //        /// <p>
    //        /// All the other methods in this class invoke this method, although objects
    //        /// may be cached after being instantiated by this method. All object
    //        /// instantiation within this class is performed by this method.
    //        /// </p>
    //        /// </remarks>
    //        /// <param name="name">The name of the object.</param>
    //        /// <param name="definition">
    //        /// The object definition for the object that is to be instantiated.
    //        /// </param>
    //        /// <param name="arguments">
    //        /// The arguments to use if creating a prototype using explicit arguments to
    //        /// a <see lang="static"/>  factory method. If there is no factory method and the
    //        /// supplied <paramref name="arguments"/> array is not <see lang="null"/>,
    //        /// then match the argument values by type and call the object's constructor.
    //        /// </param>
    //        /// <returns>
    //        /// A new instance of the object.
    //        /// </returns>
    //        /// <exception cref="Spring.Objects.ObjectsException">
    //        /// In case of errors.
    //        /// </exception>
    //        protected internal abstract object CreateObject(string name, RootObjectDefinition definition, object[] arguments);

    /// <summary>
    /// Create an object instance for the given object definition.
    /// </summary>
    /// <param name="name">The name of the object.</param>
    /// <param name="definition">
    /// The object definition for the object that is to be instantiated.
    /// </param>
    /// <param name="arguments">
    /// The arguments to use if creating a prototype using explicit arguments to
    /// a static factory method. It is invalid to use a non-<see langword="null"/> arguments value
    /// in any other case.
    /// </param>
    /// <param name="allowEagerCaching">
    /// Whether eager caching of singletons is allowed... typically true for
    /// singlton objects, but never true for inner object definitions.
    /// </param>
    /// <param name="suppressConfigure">
    /// Create instance only - suppress injecting dependencies yet.
    /// </param>
    /// <returns>
    /// A new instance of the object.
    /// </returns>
    /// <exception cref="Spring.Objects.ObjectsException">
    /// In case of errors.
    /// </exception>
    /// <remarks>
    /// <p>
    /// The object definition will already have been merged with the parent
    /// definition in case of a child definition.
    /// </p>
    /// <p>
    /// All the other methods in this class invoke this method, although objects
    /// may be cached after being instantiated by this method. All object
    /// instantiation within this class is performed by this method.
    /// </p>
    /// </remarks>
    protected internal abstract object InstantiateObject(string name, RootObjectDefinition definition, object[] arguments,
        bool allowEagerCaching, bool suppressConfigure);

    /// <summary>
    /// Destroy the target object.
    /// </summary>
    /// <remarks>
    /// <p>
    /// Must destroy objects that depend on the given object before the object itself,
    /// nor throw an exception.
    /// </p>
    /// </remarks>
    /// <param name="name">
    /// The name of the object.
    /// </param>
    /// <param name="target">
    /// The target object instance to destroyed.
    /// </param>
    protected abstract void DestroyObject(string name, object target);

    /// <summary>
    /// Does this object factory contain an object definition with the
    /// supplied <paramref name="name"/>?
    /// </summary>
    /// <remarks>
    /// <p>
    /// Does not consider any hierarchy this factory may participate in.
    /// Invoked by
    /// <see cref="Spring.Objects.Factory.Support.AbstractObjectFactory.ContainsObject"/>
    /// when no cached singleton instance is found.
    /// </p>
    /// </remarks>
    /// <param name="name">
    /// The name of the object to look for.
    /// </param>
    /// <returns>
    /// <see lang="true"/> if this object factory contains an object
    /// definition with the supplied <paramref name="name"/>.
    /// </returns>
    public abstract bool ContainsObjectDefinition(string name);

    /// <summary>
    /// Adds the supplied <paramref name="singleton"/> (object) to this factory's
    /// singleton cache.
    /// </summary>
    /// <remarks>
    /// <p>
    /// To be called for eager registration of singletons, e.g. to be able to
    /// resolve circular references.
    /// </p>
    /// <note>
    /// If a singleton has already been registered under the same name as
    /// the supplied <paramref name="name"/>, then the old singleton will
    /// be replaced.
    /// </note>
    /// </remarks>
    /// <param name="name">The name of the object.</param>
    /// <param name="singleton">The singleton object.</param>
    /// <exception cref="System.ArgumentNullException">
    /// If the <paramref name="name"/> argument is <see langword="null"/>
    /// or consists wholly of whitespace characters; or if the
    /// <paramref name="singleton"/> is <see langword="null"/>.
    /// </exception>
    protected virtual void AddSingleton(string name, object singleton)
    {
        AssertUtils.ArgumentHasText(name, "The object name must not be empty.");
        AssertUtils.ArgumentNotNull(singleton, "singleton");
        SingletonSlot slot = GetSingletonSlot(name);
        bool lockTaken = false;
        try
        {
            CreationMonitor.Enter(slot, ref lockTaken);
            lock (singletonCache)
            {
                singletonCache[name] = singleton;
                registeredSingletons.Add(name);
                slot.Set(singleton);
            }
        }
        finally
        {
            if (lockTaken)
            {
                Monitor.Exit(slot);
            }
        }
    }

    /// <summary>
    /// Return the object name, stripping out the factory dereference prefix if
    /// necessary, and resolving aliases to canonical names.
    /// </summary>
    /// <param name="name">
    /// The transformed name of the object.
    /// </param>
    protected string TransformedObjectName(string name)
    {
        string objectName = ObjectFactoryUtils.TransformedObjectName(name);

        // handle aliasing, without hashing the name while there are no aliases
        return aliases.Count > 0 && aliasMap.TryGetValue(objectName, out string canonicalName) ? canonicalName : objectName;
    }

    /// <summary>
    /// Ensures, that the given name is prefixed with <see cref="ObjectFactoryUtils.FactoryObjectPrefix"/>
    /// if it incidentially already starts with this prefix. This avoids troubles when dereferencing
    /// the object name during <see cref="ObjectFactoryUtils.TransformedObjectName"/>
    /// </summary>
    protected string OriginalObjectName(string name)
    {
        string objectName = TransformedObjectName(name);
        if (name.StartsWith(ObjectFactoryUtils.FactoryObjectPrefix))
        {
            objectName = ObjectFactoryUtils.FactoryObjectPrefix + objectName;
        }

        return objectName;
    }

    /// <summary>
    /// Determines whether the specified name is defined as an alias as opposed
    /// to the name of an actual object definition.
    /// </summary>
    /// <param name="name">The object name to check.</param>
    /// <returns>
    /// 	<c>true</c> if the specified name is alias; otherwise, <c>false</c>.
    /// </returns>
    protected bool IsAlias(string name)
    {
        return aliasMap.ContainsKey(name);
    }

    /// <summary>
    /// Return a <see cref="Spring.Objects.Factory.Support.RootObjectDefinition"/>,
    /// even by traversing parent if the parameter is a child definition.
    /// </summary>
    /// <param name="name">
    /// The name of the object.
    /// </param>
    /// <param name="includingAncestors">
    /// Are ancestors to be included in the merge?
    /// </param>
    /// <remarks>
    /// <p>
    /// Will ask the parent object factory if not found in this instance.
    /// </p>
    /// </remarks>
    /// <returns>
    /// A merged <see cref="Spring.Objects.Factory.Support.RootObjectDefinition"/>
    /// with overridden properties.
    /// </returns>
    public virtual RootObjectDefinition GetMergedObjectDefinition(string name, bool includingAncestors)
    {
        return GetMergedObjectDefinition(name, GetObjectDefinition(name, includingAncestors));
    }

    /// <summary>
    /// Return a <see cref="Spring.Objects.Factory.Support.RootObjectDefinition"/>,
    /// even by traversing parent if the parameter is a child definition.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="od">The od.</param>
    /// <returns>
    /// A merged <see cref="Spring.Objects.Factory.Support.RootObjectDefinition"/>
    /// with overridden properties.
    /// </returns>
    protected internal virtual RootObjectDefinition GetMergedObjectDefinition(string name, IObjectDefinition od)
    {
        return GetMergedLocalObjectDefinition(name) ?? GetMergedObjectDefinitionInternal(name, od);
    }

    /// <summary>
    /// Return a <see cref="Spring.Objects.Factory.Support.RootObjectDefinition"/>,
    /// even by traversing parent if the parameter is a child definition.
    /// </summary>
    /// <returns>
    /// A merged <see cref="Spring.Objects.Factory.Support.RootObjectDefinition"/>
    /// with overridden properties.
    /// </returns>
    protected internal virtual RootObjectDefinition GetMergedObjectDefinitionInternal(string name, IObjectDefinition od)
    {
        if (od == null)
        {
            return null;
        }

        // Only cache the merged bean definition if we're already about to create an
        // instance of the object, or at least have already created an instance before.
        // Never that of a definition of the parent: what is cached counts as a definition of this factory, so that
        // GetObject would create an object of its own instead of asking the parent for its one.
        if (!CacheObjectMetadata || !IsObjectEligibleForMetadataCaching(name) || IsDefinitionOfParent(name, od))
        {
            return MergeObjectDefinition(name, od);
        }

        // Nothing that was merged from a definition that has been replaced may get into the cache, where another thread
        // could read it. The caller read the definition, so it can have been replaced already, or it is replaced while
        // it is merged here.
        int replaced = replacedDefinitions;
        bool isCurrent = replaced == 0 || GetObjectDefinition(name, true) is not { } current || ReferenceEquals(current, od);
        RootObjectDefinition merged = MergeObjectDefinition(name, od);
        if (!isCurrent)
        {
            return merged;
        }

        lock (mergedDefinitionsLock)
        {
            // the same instance for all who ask for it
            return replaced == replacedDefinitions ? mergedObjectDefinitions.GetOrAdd(name, merged) : merged;
        }
    }

    private bool IsDefinitionOfParent(string name, IObjectDefinition od) =>
        ParentObjectFactory != null
        && !ContainsObjectDefinition(TransformedObjectName(name))
        && ReferenceEquals(GetObjectDefinition(name, true), od);

    private RootObjectDefinition MergeObjectDefinition(string name, IObjectDefinition od)
    {
        if (od.ParentName == null)
        {
            return CreateRootObjectDefinition(od);
        }

        IObjectDefinition pod = null;
        if (!name.Equals(od.ParentName))
        {
            pod = GetMergedObjectDefinition(TransformedObjectName(od.ParentName), true);
        }
        else if (ParentObjectFactory is AbstractObjectFactory factory)
        {
            pod = factory.GetMergedObjectDefinition(od.ParentName, true);
        }

        if (pod == null)
        {
            throw new NoSuchObjectDefinitionException(od.ParentName, $"Parent name '{od.ParentName}' is equal to object name '{name}' - " + "cannot be resolved without an AbstractObjectFactory parent.");
        }

        RootObjectDefinition mod = CreateRootObjectDefinition(pod);
        mod.OverrideFrom(od);
        return mod;
    }

    /// <summary>
    /// Gets the merged local object definition.
    /// </summary>
    /// <param name="objectName">Name of the object.</param>
    /// <returns>
    /// Merged RootBeanDefinition, traversing the parent bean definition
    /// if the specified bean corresponds to a child bean definition.
    /// </returns>
    protected RootObjectDefinition GetMergedLocalObjectDefinition(string objectName)
    {
        mergedObjectDefinitions.TryGetValue(objectName, out var mbd);
        return mbd; // ?? GetMergedObjectDefinition(objectName, GetObjectDefinition(objectName));
    }

    /// <summary>
    /// Determines whether the metadata for the specified object name is eligible for caching.
    /// </summary>
    /// <param name="beanName">Name of the bean.</param>
    /// <returns>
    /// 	<c>true</c> if [is object eligible for metadata caching] [the specified bean name]; otherwise, <c>false</c>.
    /// </returns>
    protected virtual bool IsObjectEligibleForMetadataCaching(string beanName)
    {
        return alreadyCreated.ContainsKey(beanName);
    }

    protected bool CacheObjectMetadata
    {
        get => cacheObjectMetadata;
        set => cacheObjectMetadata = value;
    }

    /// <summary>
    /// Creates the root object definition.
    /// </summary>
    /// <param name="templateDefinition">The template definition to base root definition on.</param>
    /// <returns>Root object definition.</returns>
    protected virtual RootObjectDefinition CreateRootObjectDefinition(IObjectDefinition templateDefinition)
    {
        return new RootObjectDefinition(templateDefinition);
    }

    /// <summary>
    /// Register a new object definition with this registry.
    /// </summary>
    /// <param name="name">
    /// The name of the object instance to register.
    /// </param>
    /// <param name="objectDefinition">
    /// The definition of the object instance to register.
    /// </param>
    /// <exception cref="Spring.Objects.ObjectsException">
    /// If the object definition is invalid.
    /// </exception>
    /// <seealso cref="Spring.Objects.Factory.Support.IObjectDefinitionRegistry.RegisterObjectDefinition(string, IObjectDefinition)"/>
    public abstract void RegisterObjectDefinition(string name, IObjectDefinition objectDefinition);

    /// <summary>
    /// Return the registered
    /// <see cref="Spring.Objects.Factory.Config.IObjectDefinition"/> for the
    /// given object, allowing access to its property values and constructor
    /// argument values.
    /// </summary>
    /// <param name="name">The name of the object.</param>
    /// <returns>
    /// The registered
    /// <see cref="Spring.Objects.Factory.Config.IObjectDefinition"/>.
    /// </returns>
    /// <exception cref="Spring.Objects.Factory.NoSuchObjectDefinitionException">
    /// If there is no object with the given name.
    /// </exception>
    /// <exception cref="Spring.Objects.ObjectsException">
    /// In the case of errors.
    /// </exception>
    public abstract IObjectDefinition GetObjectDefinition(string name);

    /// <summary>
    /// Return the registered
    /// <see cref="Spring.Objects.Factory.Config.IObjectDefinition"/> for the
    /// given object, allowing access to its property values and constructor
    /// argument values.
    /// </summary>
    /// <param name="name">The name of the object.</param>
    /// <param name="includeAncestors">Whether to search parent object factories.</param>
    /// <returns>
    /// The registered
    /// <see cref="Spring.Objects.Factory.Config.IObjectDefinition"/>.
    /// </returns>
    /// <exception cref="Spring.Objects.Factory.NoSuchObjectDefinitionException">
    /// If there is no object with the given name.
    /// </exception>
    /// <exception cref="Spring.Objects.ObjectsException">
    /// In the case of errors.
    /// </exception>
    public abstract IObjectDefinition GetObjectDefinition(string name, bool includeAncestors);

    /// <summary>
    /// Gets the type for the given FactoryObject.
    /// </summary>
    /// <param name="factoryObject">The factory object instance to check.</param>
    /// <returns>the FactoryObject's object type</returns>
    protected virtual Type GetTypeForFactoryObject(IFactoryObject factoryObject)
    {
        try
        {
            return factoryObject.ObjectType;
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "FactoryObject threw exception from ObjectType, despite the contract saying " +
                               "that it should return null if the type of its object cannot be determined yet");
            return null;
        }
    }

    /// <summary>
    /// Gets the object type for the given FactoryObject definition, as far as possible.
    /// Only called if there is no singleton instance registered for the target object already.
    /// </summary>
    /// <remarks>
    /// The default implementation creates the FactoryObject via <code>GetObject</code>
    /// to call its <code>ObjectType</code> property. Subclasses are encouraged to optimize
    /// this, typically by just instantiating the FactoryObject but not populating it yet,
    /// trying whether its <code>ObjectType</code> property already returns a type.
    /// If no type found, a full FactoryObject creation as performed by this implementation
    /// should be used as fallback.
    /// </remarks>
    /// <param name="objectName">Name of the object.</param>
    /// <param name="mod">The merged object definition for the object.</param>
    /// <returns>The type for the object if determinable, or <code>null</code> otherwise</returns>
    protected virtual Type GetTypeForFactoryObject(string objectName, RootObjectDefinition mod)
    {
        if (!mod.IsSingleton)
        {
            return null;
        }

        try
        {
            IFactoryObject factoryObject = GetFactoryObject(objectName);
            return GetTypeForFactoryObject(factoryObject);
        }
        catch (ObjectCreationException ex)
        {
            // Can only happen when getting a FactoryObject.
            log.LogWarning(ex, "Ignoring object creation exception on FactoryObject type check");
            return null;
        }
    }

    /// <summary>
    /// Mark the specified bean as already created (or about to be created).
    /// </summary>
    /// <remarks>
    /// This allows the bean factory to optimize its caching for repeated
    /// creation of the specified bean.
    /// </remarks>
    /// <param name="objectName">The name of the object.</param>
    protected void MarkObjectAsCreated(string objectName)
    {
        if (alreadyCreated.ContainsKey(objectName))
        {
            return;
        }

        lock (mergedObjectDefinitions)
        {
            if (!alreadyCreated.ContainsKey(objectName))
            {
                // Let the bean definition get re-merged now that we're actually creating
                // the object... just in case some of its metadata changed in the meantime.
                ClearMergedObjectDefinition(objectName);
                alreadyCreated[objectName] = true;
            }
        }
    }

    /// <summary>
    /// Perform appropriate cleanup of cached metadata after bean creation failed.
    /// </summary>
    /// <param name="objectName">The name of the object</param>
    protected void CleanupAfterObjectCreationFailure(string objectName)
    {
        if (objectName == null)
        {
            // GetObject(null) has failed because of the name, and the caller gets that exception.
            return;
        }

        lock (mergedObjectDefinitions)
        {
            alreadyCreated.TryRemove(objectName, out _);
        }
    }

    /// <summary>
    /// Predict the eventual object type (of the processed object instance) for the
    /// specified object.
    /// </summary>
    /// <remarks>
    /// Does not need to handle FactoryObjects specifically, since it is only
    /// supposed to operate on the raw object type.
    /// This implementation is simplistic in that it is not able to
    /// handle factory methods and InstantiationAwareBeanPostProcessors.
    /// It only predicts the object type correctly for a standard object.
    /// To be overridden in subclasses, applying more sophisticated type detection.
    /// </remarks>
    /// <param name="objectName">Name of the object.</param>
    /// <param name="mod">The merged object definition to determine the type for. May be <c>null</c></param>
    /// <returns>The type of the object, or <code>null</code> if not predictable</returns>
    protected virtual Type PredictObjectType(string objectName, RootObjectDefinition mod)
    {
        if (mod == null || StringUtils.HasText(mod.FactoryObjectName))
        {
            return null;
        }

        return ResolveObjectType(mod, objectName);
    }

    /// <summary>
    /// Get the object for the given object instance, either the object
    /// instance itself or its created object in case of an
    /// <see cref="Spring.Objects.Factory.IFactoryObject"/>.
    /// </summary>
    /// <param name="instance">The object instance.</param>
    /// <param name="name">
    /// The name that may include the factory dereference prefix (=the requested name).
    /// </param>
    /// <param name="canonicalName">
    /// The canonical object name
    /// </param>
    /// <param name="rod">the merged object definition</param>
    /// <returns>
    /// The singleton instance of the object.
    /// </returns>
    protected internal virtual object GetObjectForInstance(object instance, string name, string canonicalName, RootObjectDefinition rod)
    {
        // don't let calling code try to dereference the
        // object factory if the object isn't a factory
        if (IsFactoryDereference(name) && !(ObjectUtils.IsAssignable(typeof(IFactoryObject), instance)))
        {
            throw new ObjectIsNotAFactoryException(canonicalName, instance);
        }

        // now we have the object instance, which may be a normal object
        // or an IFactoryObject. If it's an IFactoryObject and the caller wants
        // a reference to the factory there's nothing more to do

        // it's a normal object ?
        if (!ObjectUtils.IsAssignable(typeof(IFactoryObject), instance))
        {
            log.LogDebug("Calling code asked for normal instance for name '{CanonicalName}'.", canonicalName);

            return instance;
        }

        // the user wants the factory itself ?
        if (!ObjectUtils.IsAssignable(typeof(IFactoryObject), instance) || IsFactoryDereference(name))
        {
            if (log.IsEnabled(LogLevel.Debug))
            {
                log.LogDebug("Calling code asked for IFactoryObject instance for name '{ObjectName}'.",
                    TransformedObjectName(name));
            }

            return instance;
        }

        log.LogDebug("Object with name '{CanonicalName}' is a factory object.", canonicalName);

        object resultInstance = null;

        if (rod == null)
        {
            factoryObjectProductCache.TryGetValue(canonicalName, out resultInstance);
        }

        if (resultInstance == null)
        {
            // what the factory object asks for is part of getting its product
            using ThreadCreations creations = ThreadCreations.Enter();

            log.LogDebug("Dereferencing Object with name '{CanonicalName}'", canonicalName);

            // return object instance from factory...
            IFactoryObject factory = (IFactoryObject) instance;

            if (rod == null && ContainsObjectDefinition(canonicalName))
            {
                rod = GetMergedObjectDefinition(canonicalName, true);
            }

            // one that is left to this thread is not in the cache, and gives the thread one product all the same
            if (creations.Find(this, canonicalName) is { } left && ReferenceEquals(left.Instance, factory) && factory.IsSingleton)
            {
                resultInstance = left.Product ??= GetObjectFromFactoryObject(factory, canonicalName, rod);
            }
            else if (factory.IsSingleton && ContainsSingleton(canonicalName))
            {
                bool nested = Monitor.IsEntered(factoryObjectProductCache);
                bool lockTaken = false;
                try
                {
                    CreationMonitor.Enter(factoryObjectProductCache, ref lockTaken);
                    if (!factoryObjectProductCache.TryGetValue(canonicalName, out resultInstance))
                    {
                        if (!nested)
                        {
                            CreationMonitor.BeginCreation(factoryObjectProductCache);
                        }

                        resultInstance = GetObjectFromFactoryObject(factory, canonicalName, rod);
                        if (resultInstance != null)
                        {
                            CacheProduct(canonicalName, factory, resultInstance);
                        }
                    }
                }
                finally
                {
                    if (lockTaken)
                    {
                        if (!nested)
                        {
                            CreationMonitor.EndCreation(factoryObjectProductCache);
                        }

                        Monitor.Exit(factoryObjectProductCache);
                    }
                }
            }
            else
            {
                resultInstance = GetObjectFromFactoryObject(factory, canonicalName, rod);
            }

            if (resultInstance == null)
            {
                throw new FactoryObjectNotInitializedException(canonicalName,
                    "Factory object returned null object - "
                    + "possible cause: not fully initialized due to "
                    + "circular object reference.");
            }
        }
        else
        {
            log.LogDebug("Returning factory product from cache for Object with name '{CanonicalName}'", canonicalName);
        }

        return resultInstance;
    }

    /// <summary>
    /// Keeps the product of a singleton factory, unless the factory was destroyed or replaced while it made it.
    /// </summary>
    private void CacheProduct(string name, object factory, object product)
    {
        lock (singletonCache)
        {
            if (ReferenceEquals(singletonCache[name], factory))
            {
                factoryObjectProductCache[name] = product;
            }
        }
    }

    /// <summary>
    /// Obtain an object to expose from the given IFactoryObject.
    /// </summary>
    /// <param name="factory">The IFactoryObject instance.</param>
    /// <param name="objectName">Name of the object.</param>
    /// <param name="rod">The merged object definition.</param>
    /// <returns>The object obtained from the IFactoryObject</returns>
    /// <exception cref="ObjectCreationException">If IFactoryObject object creation failed.</exception>
    private object GetObjectFromFactoryObject(IFactoryObject factory, string objectName, RootObjectDefinition rod)
    {
        object instance;

        try
        {
            instance = factory.GetObject();
        }
        catch (FactoryObjectNotInitializedException ex)
        {
            throw new ObjectCurrentlyInCreationException(
                rod.ResourceDescription, objectName, ex);
        }
        catch (Exception ex)
        {
            throw new ObjectCreationException(rod.ResourceDescription, objectName,
                "FactoryObject threw exception on object creation.", ex);
        }

        // Do not accept a null value for a FactoryBean that's not fully
        // initialized yet: Many FactoryBeans just return null then.
        if (instance == null && IsSingletonCurrentlyInCreation(objectName))
        {
            throw new ObjectCurrentlyInCreationException(rod.ResourceDescription, objectName,
                "FactoryObject which is currently in creation returned null from GetObject.");
        }

        if (factory is IConfigurableFactoryObject)
        {
            IConfigurableFactoryObject configurableFactory = (IConfigurableFactoryObject) factory;

            if (log.IsEnabled(LogLevel.Debug))
            {
                log.LogDebug("Factory object with name '{ObjectName}' is configurable.", TransformedObjectName(objectName));
            }

            if (configurableFactory.ProductTemplate != null)
            {
                ApplyObjectPropertyValues(instance, objectName, configurableFactory.ProductTemplate);
            }
        }

        if (instance != null)
        {
            try
            {
                instance = PostProcessObjectFromFactoryObject(instance, objectName);
            }
            catch (Exception ex)
            {
                throw new ObjectCreationException(rod.ResourceDescription, objectName,
                    "Post-processing of the FactoryObject's object failed.", ex);
            }
        }

        return instance;
    }

    /// <summary>
    /// Post-process the given object that has been obtained from the FactoryObject.
    /// The resulting object will be exposed for object references.
    /// </summary>
    /// <remarks>The default implementation simply returns the given object
    /// as-is.  Subclasses may override this, for example, to apply
    /// post-processors.</remarks>
    /// <param name="instance">The instance obtained from the IFactoryObject.</param>
    /// <param name="objectName">Name of the object.</param>
    /// <returns>The object instance to expose</returns>
    /// <exception cref="ObjectsException">if any post-processing failed.</exception>
    protected virtual object PostProcessObjectFromFactoryObject(object instance, string objectName)
    {
        return instance;
    }

    /// <summary>
    /// Convenience method to pull an <see cref="Spring.Objects.Factory.IFactoryObject"/>
    /// from this factory.
    /// </summary>
    /// <param name="objectName">
    /// The name of the factory object to be retrieved. If this name is not a valid
    /// <see cref="Spring.Objects.Factory.IFactoryObject"/> name, it will be converted
    /// into one.
    /// </param>
    /// <returns>
    /// The <see cref="Spring.Objects.Factory.IFactoryObject"/> associated with the
    /// supplied <paramref name="objectName"/>.
    /// </returns>
    protected IFactoryObject GetFactoryObject(string objectName)
    {
        if (!ObjectFactoryUtils.IsFactoryDereference(objectName))
        {
            objectName = ObjectFactoryUtils.BuildFactoryObjectName(objectName);
        }

        return (IFactoryObject) GetObject(objectName);
    }

    /// <summary>
    /// Is the supplied <paramref name="name"/> a factory object dereference?
    /// </summary>
    protected bool IsFactoryDereference(string name)
    {
        return ObjectFactoryUtils.IsFactoryDereference(name);
    }

    /// <summary>
    /// Determines whether the type of the given object definition matches the
    /// specified target type.
    /// </summary>
    /// <remarks>Allows for lazy load of the actual object type, provided that the
    /// type match can be determined otherwise.
    /// <para>The default implementation simply delegates to the standard
    /// <code>ResolveObjectType</code> method.  Subclasses may override this to use
    /// a differnt strategy.</para>
    /// </remarks>
    /// <param name="objectName">Name of the object (for error handling purposes).</param>
    /// <param name="rod">The merged object definition to determine the type for.</param>
    /// <param name="targetType">Type to match against (never null).</param>
    /// <returns>
    /// 	<c>true</c> if object definition matches tye specified target type; otherwise, <c>false</c>.
    /// </returns>
    /// <exception cref="CannotLoadObjectTypeException">if we failed to load the type.</exception>"
    protected bool IsObjectTypeMatch(string objectName, RootObjectDefinition rod, Type targetType)
    {
        Type objectType = ResolveObjectType(rod, objectName);
        return (objectType != null && targetType.IsAssignableFrom(objectType));
    }

    /// <summary>
    /// Resolves the type of the object for the specified object definition resolving
    /// an object type name to a Type (if necessary) and storing the resolved Type
    /// in the object definition for further use.
    /// </summary>
    /// <param name="rod">The merged object definition to dertermine the type for.</param>
    /// <param name="objectName">Name of the object (for error handling purposes).</param>
    /// <returns></returns>
    protected Type ResolveObjectType(RootObjectDefinition rod, string objectName)
    {
        try
        {
            if (rod.HasObjectType)
            {
                return rod.ObjectType;
            }

            return rod.ResolveObjectType();
        }
        catch (TypeLoadException e)
        {
            throw new CannotLoadObjectTypeException(rod.ResourceDescription, objectName, rod.ObjectTypeName, e);
        }
    }

    /// <summary>
    /// Is the object (definition) with the supplied <paramref name="name"/> an
    /// <see cref="Spring.Objects.Factory.IFactoryObject"/>?
    /// </summary>
    /// <param name="name">The name of the object to be checked.</param>
    /// <returns>
    /// <see lang="true"/> the object (definition) with the supplied
    /// <paramref name="name"/> an <see cref="Spring.Objects.Factory.IFactoryObject"/>?
    /// </returns>
    protected bool IsFactoryObject(string name)
    {
        string objectName = TransformedObjectName(name);
        object objectInstance = GetSingleton(objectName);

        if (objectInstance != null)
        {
            return (objectInstance is IFactoryObject);
        }
        else
        {
            RootObjectDefinition definition = GetMergedObjectDefinition(objectName, false);
            if (definition != null)
            {
                return typeof(IFactoryObject).IsAssignableFrom(PredictObjectType(objectName, definition));
            }
            else
            {
                if (parentObjectFactory != null)
                {
                    return ((AbstractObjectFactory) parentObjectFactory).IsFactoryObject(name);
                }
                else
                {
                    throw new NoSuchObjectDefinitionException(objectName,
                        "Cannot find definition for object [" + objectName
                                                              + "]");
                }
            }
        }
    }

    /// <summary>
    /// Remove the object identified by the supplied <paramref name="name"/>
    /// from this factory's singleton cache.
    /// </summary>
    /// <param name="name">
    /// The name of the object that is to be removed from the singleton
    /// cache.
    /// </param>
    /// <exception cref="System.ArgumentNullException">
    /// If the <paramref name="name"/> argument is <see langword="null"/> or
    /// consists wholly of whitespace characters.
    /// </exception>
    protected void RemoveSingleton(string name)
    {
        AssertUtils.ArgumentHasText(name, "name");
        SingletonSlot slot = GetSingletonSlot(name);
        bool lockTaken = false;
        try
        {
            CreationMonitor.Enter(slot, ref lockTaken);
            lock (singletonCache)
            {
                singletonCache.Remove(name);
                slot.Set(null);
                factoryObjectProductCache.TryRemove(name, out _);
            }
        }
        finally
        {
            if (lockTaken)
            {
                Monitor.Exit(slot);
            }
        }
    }

    /// <summary>
    /// Return the names of objects in the singleton cache that match the given
    /// object type (including subclasses).
    /// </summary>
    /// <param name="type">
    /// The class or interface to match, or <see langword="null"/> for all object names.
    /// </param>
    /// <remarks>
    /// <p>
    /// Will <i>not</i> consider <see cref="Spring.Objects.Factory.IFactoryObject"/>s
    /// as the type of their created objects is not known before instantiation.
    /// </p>
    /// <p>
    /// Does not consider any hierarchy this factory may participate in.
    /// </p>
    /// </remarks>
    /// <returns>
    /// The names of objects in the singleton cache that match the given
    /// object type (including subclasses), or an empty array if none.
    /// </returns>
    public virtual IList<string> GetSingletonNames(Type type)
    {
        DictionaryEntry[] singletons;
        lock (singletonCache)
        {
            // not CopyTo, which doesn't keep the order
            singletons = singletonCache.Cast<DictionaryEntry>().ToArray();
        }

        List<string> matches = new List<string>();
        foreach (DictionaryEntry singleton in singletons)
        {
            if (type.IsAssignableFrom(singleton.Value.GetType()))
            {
                matches.Add((string) singleton.Key);
            }
        }

        return matches;
    }

    /// <summary>
    /// Determines whether the object with the given name matches the specified type.
    /// </summary>
    /// <remarks>More specifically, check whether a GetObject call for the given name
    /// would return an object that is assignable to the specified target type.
    /// Translates aliases back to the corresponding canonical instance name.
    /// Will ask the parent factory if the instance cannot be found in this factory instance.
    /// </remarks>
    /// <param name="name">The name of the object to query.</param>
    /// <param name="targetType">Type of the target to match against.</param>
    /// <returns>
    /// 	<c>true</c> if the object type matches; otherwise, <c>false</c>
    /// if it doesn't match or cannot be determined yet.
    /// </returns>
    /// <exception cref="NoSuchObjectDefinitionException">Ff there is no object with the given name
    /// </exception>
    public bool IsTypeMatch(string name, Type targetType)
    {
        string objectName = TransformedObjectName(name);
        Type typeToMatch = (targetType != null ? targetType : typeof(object));

        //Check manually registered singletons.
        object objectInstance = GetSingleton(objectName);
        if (objectInstance != null)
        {
            if (objectInstance is IFactoryObject)
            {
                if (!IsFactoryDereference(name))
                {
                    Type type = GetTypeForFactoryObject((IFactoryObject) objectInstance);
                    return (type != null && typeToMatch.IsAssignableFrom(type));
                }
                else
                {
                    return typeToMatch.IsAssignableFrom(objectInstance.GetType());
                }
            }
            else
            {
                return !IsFactoryDereference(name) && typeToMatch.IsAssignableFrom(objectInstance.GetType());
            }
        }
        else
        {
            // No singleton instance found -> check object definition
            IObjectFactory parentFactory = ParentObjectFactory;
            if (parentFactory != null && !ContainsObjectDefinition(objectName))
            {
                // No object definition found in this factory -> delegate to parent
                return parentFactory.IsTypeMatch(OriginalObjectName(name), targetType);
            }

            RootObjectDefinition mod = GetMergedObjectDefinition(objectName, false);
            Type objectType = PredictObjectType(objectName, mod);

            if (objectType == null)
            {
                return false;
            }

            // Check object class whether we're dealing with a FactoryObject
            if (typeof(IFactoryObject).IsAssignableFrom(objectType))
            {
                if (!IsFactoryDereference(name))
                {
                    // If it's a FactoryObject, we want to look at what it creates, not the factory class.
                    Type type = GetTypeForFactoryObject(objectName, mod);
                    return (type != null && typeToMatch.IsAssignableFrom(type));
                }
                else
                {
                    return typeToMatch.IsAssignableFrom(objectType);
                }
            }
            else
            {
                return !IsFactoryDereference(name) && typeToMatch.IsAssignableFrom(objectType);
            }
        }
    }

    /// <summary>
    /// Determines whether the object with the given name matches the specified type.
    /// </summary>
    /// <remarks>More specifically, check whether a GetObject call for the given name
    /// would return an object that is assignable to the specified target type.
    /// Translates aliases back to the corresponding canonical instance name.
    /// Will ask the parent factory if the instance cannot be found in this factory instance.
    /// </remarks>
    /// <param name="name">The name of the object to query.</param>
    /// <typeparam name="T">Type of the target to match against.</typeparam>
    /// <returns>
    /// 	<c>true</c> if the object type matches; otherwise, <c>false</c>
    /// if it doesn't match or cannot be determined yet.
    /// </returns>
    /// <exception cref="NoSuchObjectDefinitionException">Ff there is no object with the given name
    /// </exception>
    public bool IsTypeMatch<T>(string name)
    {
        return IsTypeMatch(name, typeof(T));
    }

    /// <summary>
    /// Determines the <see cref="System.Type"/> of the object with the
    /// supplied <paramref name="name"/>.
    /// </summary>
    /// <remarks>
    /// <p>
    /// More specifically, checks the <see cref="System.Type"/> of object that
    /// <see cref="Spring.Objects.Factory.IObjectFactory.GetObject(string)"/> would return.
    /// For an <see cref="Spring.Objects.Factory.IFactoryObject"/>, returns the
    /// <see cref="System.Type"/> of object that the
    /// <see cref="Spring.Objects.Factory.IFactoryObject"/> creates.
    /// </p>
    /// <p>
    /// Please note that (prototype) objects created via a factory method or
    /// <see cref="Spring.Objects.Factory.IFactoryObject"/> objects are handled
    /// slightly differently, in that we <b>don't</b> want to needlessly create
    /// instances of such objects just to determine the <see cref="System.Type"/>
    /// of object that they create.
    /// </p>
    /// </remarks>
    /// <param name="name">The name of the object to query.</param>
    /// <returns>
    /// The <see cref="System.Type"/> of the object or <see langword="null"/>
    /// if not determinable.
    /// </returns>
    public virtual Type GetType(string name)
    {
        string objectName = TransformedObjectName(name);

        // check manually registered singletons...
        object objectInstance = GetSingleton(objectName);

        if (objectInstance != null)
        {
            IFactoryObject factoryObject = objectInstance as IFactoryObject;
            if (factoryObject != null && !IsFactoryDereference(name))
            {
                return GetTypeForFactoryObject(factoryObject);
            }
            else
            {
                return objectInstance.GetType();
            }
        }
        else
        {
            // No singleton instance found -> check object definition.
            IObjectFactory parentFactory = ParentObjectFactory;
            if (parentFactory != null && !ContainsObjectDefinition(objectName))
            {
                // No object definition found in this factory -> delegate to parent.
                return parentFactory.GetType(OriginalObjectName(name));
            }

            RootObjectDefinition mod = GetMergedObjectDefinition(objectName, false);
            Type objectType = PredictObjectType(objectName, mod);

            if (objectType != null && typeof(IFactoryObject).IsAssignableFrom(objectType))
            {
                if (!IsFactoryDereference(name))
                {
                    // If it's a FactoryObject, we want to look at what it creates, not the factory class.
                    return GetTypeForFactoryObject(objectName, mod);
                }
                else
                {
                    return objectType;
                }
            }
            else
            {
                return (!IsFactoryDereference(name) ? objectType : null);
            }
        }
    }

    /// <summary>
    /// Determines the <see cref="System.Type"/> of the object defined
    /// by the supplied object <paramref name="definition"/>.
    /// </summary>
    /// <remarks>
    /// <p>
    /// This, the default, implementation returns <see lang="null"/>
    /// to indicate that the type cannot be determined. Subclasses are
    /// encouraged to try to determine the actual return
    /// <see cref="System.Type"/> here, matching their strategy of resolving
    /// factory methods in the
    /// <code>Spring.Objects.Factory.Support.AbstractObjectFactory.CreateObject</code>
    /// implementation.
    /// </p>
    /// </remarks>
    /// <param name="objectName">
    /// The name associated with the supplied object <paramref name="definition"/>.
    /// </param>
    /// <param name="definition">
    /// The <see cref="Spring.Objects.Factory.Support.RootObjectDefinition"/>
    /// that the <see cref="System.Type"/> is to be determined for.
    /// </param>
    /// <returns>
    /// The <see cref="System.Type"/> of the object defined by the supplied
    /// object <paramref name="definition"/>; or <see lang="null"/> if the
    /// <see cref="System.Type"/> cannot be determined.
    /// </returns>
    protected virtual Type GetTypeForFactoryMethod(string objectName, RootObjectDefinition definition)
    {
        return null;
    }

    /// <summary>
    /// Returns the names of the objects in the singleton cache.
    /// </summary>
    /// <remarks>
    /// <p>
    /// Does not consider any hierarchy this factory may participate in.
    /// </p>
    /// </remarks>
    /// <returns>The names of the objects in the singleton cache.</returns>
    public virtual IList<string> GetSingletonNames()
    {
        lock (singletonCache)
        {
            IEnumerable<string> keys = singletonCache.Keys.Cast<string>();
            return new List<string>(keys);
        }
    }

    /// <summary>
    /// Returns the number of objects in the singleton cache.
    /// </summary>
    /// <remarks>
    /// <p>
    /// Does not consider any hierarchy this factory may participate in.
    /// </p>
    /// </remarks>
    /// <returns>The number of objects in the singleton cache.</returns>
    public virtual int GetSingletonCount()
    {
        lock (singletonCache)
        {
            return singletonCache.Count;
        }
    }

    /// <summary>
    /// Destroys the named singleton object.
    /// </summary>
    /// <remarks>
    /// <p>
    /// Delegates to
    /// <see cref="Spring.Objects.Factory.Support.AbstractObjectFactory.DestroyObject"/>
    /// if a corresponding singleton instance is found.
    /// </p>
    /// <p>
    /// A singleton that is being created, also by the calling thread, is neither destroyed half made nor waited for,
    /// and it is not kept: it is destroyed with the factory. When <see cref="Dispose"/> runs while it is created, the
    /// thread that creates it destroys it when it has made everything it is making.
    /// </p>
    /// </remarks>
    /// <param name="name">
    /// The name of the singleton object that is to be destroyed.
    /// </param>
    /// <seealso cref="Spring.Objects.Factory.Support.AbstractObjectFactory.DestroyObject"/>
    protected virtual void DestroySingleton(string name)
    {
        // for this call only: what the destroy method of the object calls is no part of the replacement
        bool isReplacement = ReferenceEquals(t_replacing.Factory, this) && t_replacing.Name == name;
        if (isReplacement)
        {
            t_replacing = default;
        }

        UnderDestructionLock(() =>
        {
            SingletonSlot slot = GetSingletonSlot(name);
            object singletonInstance = null;
            lock (singletonCache)
            {
                // a creation can start as soon as the old definition is gone: what it makes is not of that definition
                if (isReplacement && slot.Replaced != 0 && slot.MadeFrom == slot.Replaced)
                {
                    return;
                }

                // What is being created is not destroyed under the hands of its creator, nor waited for: that thread
                // can wait for this one. It does not keep it, or destroys it itself. Until it is made the object stays
                // in the cache, where only the creator gets it, as a circle can need.
                if (slot.Creator == 0)
                {
                    singletonInstance = singletonCache[name];
                    RemoveFromCache(name, slot);
                }
                else if (ReferenceEquals(t_disposing, this))
                {
                    slot.DestroyWhenCreated = true;
                }
                else
                {
                    slot.NotToBeKept = true;
                }
            }

            // Not under the lock of the cache, because the object can use the factory while it is destroyed.
            if (singletonInstance != null)
            {
                DestroyObject(name, singletonInstance);
            }
        });
    }

    /// <summary>
    /// Check the supplied merged object definition for any possible
    /// validation errors.
    /// </summary>
    /// <param name="mergedObjectDefinition">
    /// The object definition to be checked for validation errors.
    /// </param>
    /// <param name="objectName">
    /// The name of the object associated with the supplied object definition.
    /// </param>
    /// <param name="requiredType">
    /// The <see cref="System.Type"/> the object may match. Can be an interface or
    /// superclass of the actual class. For example, if the value is the
    /// <see cref="System.Object"/> class, this method will succeed whatever the
    /// class of the returned instance.
    /// </param>
    /// <param name="arguments">
    /// The arguments to use if creating a prototype using explicit arguments to
    /// a <see lang="static"/> factory method. If there is no factory method and the
    /// supplied <paramref name="arguments"/> array is not <see lang="null"/>, then
    /// match the argument values by type and call the object's constructor.
    /// </param>
    /// <exception cref="Spring.Objects.ObjectsException">
    /// In the case of object validation errors.
    /// </exception>
    protected void CheckMergedObjectDefinition(RootObjectDefinition mergedObjectDefinition, string objectName,
        Type requiredType, params object[] arguments)
    {
        // check if required type can match according to the object definition;
        // this is only possible at this early stage for conventional objects!
        if (mergedObjectDefinition.HasObjectType)
        {
            Type objectType = mergedObjectDefinition.ObjectType;
            if (requiredType != null && StringUtils.IsNullOrEmpty(mergedObjectDefinition.FactoryMethodName)
                                     && !typeof(IFactoryObject).IsAssignableFrom(objectType)
                                     && !requiredType.IsAssignableFrom(objectType))
            {
                throw new ObjectNotOfRequiredTypeException(objectName, requiredType, objectType);
            }
        }

        // check validity of the usage of the args parameter; this can
        // only be used for prototypes constructed via a factory method...
        if (arguments != null)
        {
            if (mergedObjectDefinition.IsSingleton)
            {
                throw new ObjectDefinitionStoreException("Cannot specify arguments in the GetObject () method when "
                                                         + "referring to a singleton object definition.");
            }

            if (mergedObjectDefinition.HasObjectType
                && typeof(IFactoryObject).IsAssignableFrom(mergedObjectDefinition.ObjectType))
            {
                throw new ObjectDefinitionStoreException("Cannot specify arguments in the GetObject () method when "
                                                         + "referring to a factory object definition.");
            }

            //MLP lets skip this check for now.
            /*
            else if (StringUtils.IsNullOrEmpty(mergedObjectDefinition.FactoryMethodName))
            {
                throw new ObjectDefinitionStoreException(
                    "Can only specify arguments in the GetObject () method in " +
                        "conjunction with a factory method.");
            }
            */
        }
    }

    /// <summary>
    /// Remove the merged bean definition for the specified bean,
    /// recreating it on next access.
    /// </summary>
    /// <param name="objectName">The bean name to clear the merged definition for</param>
    protected void ClearMergedObjectDefinition(string objectName)
    {
        mergedObjectDefinitions.TryRemove(objectName, out _);
    }

    /// <summary>
    /// For a name whose definition was replaced, or whose singleton got a definition: forgets the merged definition, and
    /// lets no thread keep what it is still making from the old one.
    /// </summary>
    private protected void DefinitionReplaced(string objectName)
    {
        // In one step for a thread that is about to add a merged definition: either it comes first, and what it adds is
        // removed here, or it comes later and sees the count.
        lock (mergedDefinitionsLock)
        {
            replacedDefinitions++;
            ClearMergedObjectDefinition(objectName);
        }

        // counted after it, so that a creation that sees the count merges the new definition
        SingletonSlot slot = GetSingletonSlot(objectName);
        lock (singletonCache)
        {
            slot.Replaced++;
        }
    }

    /// <summary>
    /// <see cref="DestroySingleton"/> for a name after <see cref="DefinitionReplaced"/>: leaves a singleton that is
    /// made from the definition the name has now.
    /// </summary>
    private protected void DestroySingletonOfReplacedDefinition(string objectName)
    {
        (AbstractObjectFactory Factory, string Name) outer = t_replacing;
        t_replacing = (this, objectName);
        try
        {
            DestroySingleton(objectName);
        }
        finally
        {
            t_replacing = outer;
        }
    }

    /// <summary>
    /// The names of the objects that depend on the named one, see <see cref="DestroyObject"/>.
    /// </summary>
    private protected virtual IList<string> GetNamesOfDependants(string name) => Array.Empty<string>();

    /// <summary>
    /// Whether what depends on the object that is being destroyed is destroyed apart from it.
    /// </summary>
    private protected bool HasDependantsTaken(object instance) =>
        t_destroyingWith.DependantsTaken && ReferenceEquals(t_destroyingWith.Instance, instance);

    /// <summary>
    /// Clear the merged object definition cache, removing entries for objects
    /// which are not considered eligible for full metadata caching yet.
    /// </summary>
    /// <remarks>
    /// Typically triggered after changes to the original object definitions,
    /// e.g. after applying a <see cref="IObjectFactoryPostProcessor" />. Note that metadata
    /// for objects which have already been created at this point will be kept around.
    /// </remarks>
    public virtual void ClearMetadataCache()
    {
        var keys = new List<string>(mergedObjectDefinitions.Keys);
        foreach (var key in keys)
        {
            if (!IsObjectEligibleForMetadataCaching(key))
            {
                mergedObjectDefinitions.TryRemove(key, out _);
            }
        }
    }

    /// <summary>
    /// Gets the temporary object that is placed
    /// into the singleton cache during object resolution.
    /// </summary>
    protected object TemporarySingletonPlaceHolder => CurrentlyInCreation;

    /// <summary>
    /// Parent object factory, for object inheritance support
    /// </summary>
    private IObjectFactory parentObjectFactory;

    /// <summary>
    /// Dependency types to ignore on dependency check and autowire, as Set of
    /// Type objects: for example, string.  Default is none.
    /// </summary>
    private HybridSet ignoreDependencyTypes = new HybridSet();

    /// <summary>
    /// ObjectPostProcessors to apply in CreateObject
    /// </summary>
    internal List<IObjectPostProcessor> objectPostProcessors = new List<IObjectPostProcessor>();

    /// <summary>
    /// String Resolver applied to Autowired value injections
    /// </summary>
    private SortedSet embeddedValueResolvers = new SortedSet(ObjectOrderComparator.ObjectOrderComparatorInstance);

    /// <summary>
    /// Indicates whether any IInstantiationAwareBeanPostProcessors have been registered
    /// </summary>
    private bool hasInstantiationAwareObjectPostProcessors;

    /// <summary>
    /// Indicates whether any IDestructionAwareBeanPostProcessors have been registered
    /// </summary>
    private bool hasDestructionAwareObjectPostProcessors;

    private bool caseSensitive;

    // canonical names, keyed by alias
    private readonly ConcurrentDictionary<string, string> aliasMap;

    // The aliases in the order in which they were registered. Whoever adds one or walks them holds the lock of this
    // list, and takes no other lock under it.
    private readonly List<string> aliases = new List<string>();

    /// <summary>
    /// The singletons in the order in which they were cached.
    /// </summary>
    /// <remarks>
    /// Every use of this field and of <see cref="registeredSingletons"/> is in a <c>lock</c> on this field. That lock is
    /// taken last: no other lock is taken and no code of an object runs under it.
    /// </remarks>
    private OrderedDictionary singletonCache;

    /// <summary>
    /// The lock under which singletons are destroyed, so that one thread at a time does it, in order.
    /// </summary>
    /// <remarks>
    /// Only <see cref="Dispose"/> and <see cref="DestroySingleton"/> take it. Creating and looking up objects never does,
    /// so an object can do both while it is destroyed. A creator that destroys what was left to it goes without it.
    /// </remarks>
    private readonly object destructionLock = new object();

    /// <summary>
    /// The lock of each singleton, with what <see cref="singletonCache"/> has under that name.
    /// </summary>
    private readonly ConcurrentDictionary<string, SingletonSlot> singletonSlots;

    /// <summary>
    /// Set of registered singletons, containing the instance names in registration order
    /// </summary>
    private HashSet<string> registeredSingletons = new HashSet<string>();

    /// <summary>
    /// The singletons that are being created, with the id of the thread that creates each
    /// </summary>
    private readonly ConcurrentDictionary<string, int> singletonsInCreation;

    private readonly LogicalThreadContextSetVariable prototypesInCreation;

    /// <summary>
    /// Set that holds a <see cref="DisposableObjectAdapter"/> for each inner object of this factory that
    /// requires destruction, to be destroyed on call to Dispose.
    /// </summary>
    private SynchronizedSet disposableInnerObjects = new SynchronizedSet(new HybridSet());

    /// <summary>
    /// Set that holds a <see cref="DisposableObjectAdapter"/> for each inner object of this factory that
    /// requires destruction, to be destroyed on call to Dispose.
    /// </summary>
    protected internal ISet DisposableInnerObjects => disposableInnerObjects;

    /// <summary>
    /// Registers an <see cref="System.IDisposable"/> that destroys an instance created from an inner
    /// object definition of the object identified by <paramref name="ownerName"/>, so that it
    /// is destroyed when this factory is disposed.
    /// </summary>
    /// <remarks>
    /// Registration keeps a strong reference to <paramref name="instance"/> until the factory
    /// is disposed. Subclasses may override this method to suppress registration for owner
    /// scopes whose instances are created repeatedly (for example per-request web scopes),
    /// where tracking every created inner instance until factory shutdown would grow without
    /// bound (GH-239).
    /// </remarks>
    /// <param name="ownerName">
    /// The name of the object whose definition contains the inner object definition.
    /// </param>
    /// <param name="instance">The <see cref="DisposableObjectAdapter"/> of the inner object.</param>
    protected internal virtual void RegisterDisposableInnerObject(string ownerName, object instance)
    {
        DisposableInnerObjects.Add(instance);
    }

    /// <summary>
    /// The parent object factory, or <see langword="null"/> if there is none.
    /// </summary>
    /// <value>
    /// The parent object factory, or <see langword="null"/> if there is none.
    /// </value>
    public IObjectFactory ParentObjectFactory
    {
        get => parentObjectFactory;
        set => parentObjectFactory = value;
    }

    /// <summary>
    /// Determines whether the local object factory contains a instance of the given name,
    /// ignoring object defined in ancestor contexts.
    /// This is an alternative to <code>ContainsObject</code>, ignoring an object
    /// of the given name from an ancestor object factory.
    /// </summary>
    /// <param name="name">The name of the object to query.</param>
    /// <returns>
    /// 	<c>true</c> if objects with the specified name is defined in the local factory; otherwise, <c>false</c>.
    /// </returns>
    public bool ContainsLocalObject(string name)
    {
        string objectName = TransformedObjectName(name);
        return ((ContainsSingleton(objectName) || ContainsObjectDefinition(objectName)) &&
                (!ObjectFactoryUtils.IsFactoryDereference(name) || IsFactoryObject(objectName)));
    }

    /// <summary>
    /// Is this object a singleton?
    /// </summary>
    /// <see cref="Spring.Objects.Factory.IObjectFactory.IsSingleton"/>
    public bool IsSingleton(string name)
    {
        string objectName = TransformedObjectName(name);
        object objectInstance = GetSingleton(objectName);
        if (objectInstance != null)
        {
            IFactoryObject factoryObject = objectInstance as IFactoryObject;
            if (factoryObject != null)
            {
                return IsFactoryDereference(name) || factoryObject.IsSingleton;
            }
            else
            {
                return !IsFactoryDereference(name);
            }
        }
        else
        {
            // No singleton instance found -> check object definition
            IObjectFactory pof = ParentObjectFactory;
            if (pof != null && !ContainsObjectDefinition(objectName))
            {
                // No object definition found in this factory -> delegate to parent
                return pof.IsSingleton(OriginalObjectName(name));
            }

            RootObjectDefinition od = GetMergedObjectDefinition(objectName, false);
            if (od == null)
            {
                throw new NoSuchObjectDefinitionException(objectName);
            }

            // In case of IFactoryObject, return singleton status of created object if not a dereference
            if (od.IsSingleton)
            {
                // the predicted type, because a definition with a factory method names none, or the class of the method
                if (typeof(IFactoryObject).IsAssignableFrom(PredictObjectType(objectName, od)))
                {
                    if (IsFactoryDereference(name))
                    {
                        return true;
                    }

                    IFactoryObject factoryObject =
                        (IFactoryObject) GetObject(ObjectFactoryUtils.BuildFactoryObjectName(objectName));
                    return factoryObject.IsSingleton;
                }
                else
                {
                    return !IsFactoryDereference(name);
                }
            }
            else
            {
                return false;
            }
        }
    }

    /// <summary>
    /// Determines whether the specified object name is prototype.  That is, will GetObject
    /// always return independent instances?
    /// </summary>
    /// <param name="name">The name of the object to query</param>
    /// <returns>
    /// 	<c>true</c> if the specified object name will always deliver independent instances; otherwise, <c>false</c>.
    /// </returns>
    /// <remarks>This method returning false does not clearly indicate a singleton object.
    /// It indicated non-independent instances, which may correspond to a scoped object as
    /// well.  use the IsSingleton property to explicitly check for a shared
    /// singleton instance.
    /// <para>Translates aliases back to the corresponding canonical object name.  Will ask the
    /// parent factory if the object can not be found in this factory instance.
    /// </para>
    /// </remarks>
    /// <exception cref="NoSuchObjectDefinitionException">if there is no object with the given name.</exception>
    public bool IsPrototype(string name)
    {
        string objectName = TransformedObjectName(name);

        // an instance that exists, which may be one without a definition
        object objectInstance = GetSingleton(objectName);
        if (objectInstance != null)
        {
            // a factory object that exists is shared, what it makes may not be
            return !IsFactoryDereference(name) && objectInstance is IFactoryObject { IsSingleton: false };
        }

        IObjectFactory parentFactory = ParentObjectFactory;
        if (parentFactory != null && !ContainsObjectDefinition(objectName))
        {
            // No object definition found in this factory -> delegate to parent
            return parentFactory.IsPrototype(OriginalObjectName(name));
        }

        RootObjectDefinition od = GetMergedObjectDefinition(objectName, false);
        if (od == null)
        {
            throw new NoSuchObjectDefinitionException(objectName);
        }

        // In case of FactoryObject, return singleton status of created object if not a dereference
        if (od.IsPrototype)
        {
            // the predicted type, because a definition with a factory method names none
            return !IsFactoryDereference(name) || typeof(IFactoryObject).IsAssignableFrom(PredictObjectType(objectName, od));
        }
        else
        {
            // not a prototype, however factory object may still produce a prototype object
            if (!IsFactoryDereference(name) && typeof(IFactoryObject).IsAssignableFrom(PredictObjectType(objectName, od)))
            {
                IFactoryObject factoryObject = GetFactoryObject(objectName);
                return (!factoryObject.IsSingleton);
            }
            else
            {
                return false;
            }
        }
    }

    /// <summary>
    /// Does this object factory or one of its parent factories contain an object with the given name?
    /// </summary>
    /// <remarks>
    /// This method scans the object factory hierarchy starting with the current factory instance upwards.
    /// Use <see cref="ContainsLocalObject"/> if you want to explicitely check just this object factory instance.
    /// </remarks>
    /// <see cref="Spring.Objects.Factory.IObjectFactory.ContainsObject"/>.
    public bool ContainsObject(string name)
    {
        string objectName = TransformedObjectName(name);

        if (ContainsSingleton(objectName) || ContainsObjectDefinition(objectName))
        {
            return (!ObjectFactoryUtils.IsFactoryDereference(name) || IsFactoryObject(name));
        }

        IObjectFactory parent = ParentObjectFactory;
        return (parent != null) && parent.ContainsObject(OriginalObjectName(name));
    }

    /// <summary>
    /// Return the aliases for the given object name, if defined.
    /// </summary>
    /// <see cref="Spring.Objects.Factory.IObjectFactory.GetAliases"/>.
    public IReadOnlyList<string> GetAliases(string name)
    {
        return DoGetAliases(name);
    }

    internal List<string> DoGetAliases(string name)
    {
        string objectName = TransformedObjectName(name);
        // check if object actually exists in this object factory...
        bool isInSingletonCache = ContainsSingleton(objectName);
        if (isInSingletonCache || ContainsObjectDefinition(objectName))
        {
            // if found, gather aliases...
            var matches = new List<string>();
            lock (aliases)
            {
                foreach (string alias in aliases)
                {
                    if (0 == string.Compare(aliasMap[alias], objectName, !IsCaseSensitive))
                    {
                        matches.Add(alias);
                    }
                }
            }

            return matches;
        }

        // not found, so check parent...
        if (ParentObjectFactory != null)
        {
            return new List<string>(ParentObjectFactory.GetAliases(objectName));
        }

        throw new NoSuchObjectDefinitionException(objectName, ToString());
    }

    /// <summary>
    /// Return an instance (possibly shared or independent) of the given object name.
    /// </summary>
    /// <see cref="Spring.Objects.Factory.IObjectFactory.GetObject(string)"/>.
    public object this[string name] => GetObject(name);

    /// <summary>
    /// Return an unconfigured(!) instance (possibly shared or independent) of the given object name.
    /// </summary>
    /// <seealso cref="Spring.Objects.Factory.IObjectFactory.CreateObject(string, Type, object[])"/>
    /// <remarks>
    ///  This method will only <b>instantiate</b> the requested object. It does <b>NOT</b> inject any dependencies!
    /// </remarks>
    public object CreateObject(string name, Type requiredType, object[] arguments)
    {
        return GetObjectInternal(name, requiredType, arguments, true);
    }

    /// <summary>
    /// Return an unconfigured(!) instance (possibly shared or independent) of the given object name.
    /// </summary>
    /// <param name="name">The name of the object to return.</param>
    /// <typeparam name="T">
    /// The <see cref="System.Type"/> the object may match. Can be an interface or
    /// superclass of the actual class. For example, if the value is the
    /// <see cref="System.Object"/> class, this method will succeed whatever the
    /// class of the returned instance.
    /// </typeparam>
    /// <param name="arguments">
    /// The arguments to use if creating a prototype using explicit arguments to
    /// a <see lang="static"/> factory method. If there is no factory method and the
    /// supplied <paramref name="arguments"/> array is not <see lang="null"/>, then
    /// match the argument values by type and call the object's constructor.
    /// </param>
    /// <returns>The unconfigured(!) instance of the object.</returns>
    /// <exception cref="Spring.Objects.Factory.NoSuchObjectDefinitionException">
    /// If there's no such object definition.
    /// </exception>
    /// <exception cref="Spring.Objects.ObjectsException">
    /// If the object could not be created.
    /// </exception>
    /// <exception cref="Spring.Objects.Factory.ObjectNotOfRequiredTypeException">
    /// If the object is not of the required type.
    /// </exception>
    /// <exception cref="System.ArgumentNullException">
    /// If the supplied <paramref name="name"/> is <see langword="null"/>.
    /// </exception>
    /// <seealso cref="Spring.Objects.Factory.IObjectFactory.GetObject(string, Type, object[])"/>
    /// <remarks>
    ///  This method will only <b>instantiate</b> the requested object. It does <b>NOT</b> inject any dependencies!
    /// </remarks>
    public T CreateObject<T>(string name, object[] arguments)
    {
        return (T) CreateObject(name, typeof(T), arguments);
    }

    /// <summary>
    /// Return an instance (possibly shared or independent) of the given object name.
    /// </summary>
    /// <see cref="Spring.Objects.Factory.IObjectFactory.GetObject(string)"/>.
    public object GetObject(string name)
    {
        return GetObjectInternal(name, null, null, false);
    }

    /// <summary>
    /// Return an instance (possibly shared or independent) of the given object name.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This method allows an object factory to be used as a replacement for the
    /// Singleton or Prototype design pattern.
    /// </para>
    /// <para>
    /// Note that callers should retain references to returned objects. There is no
    /// guarantee that this method will be implemented to be efficient. For example,
    /// it may be synchronized, or may need to run an RDBMS query.
    /// </para>
    /// <para>
    /// Will ask the parent factory if the object cannot be found in this factory
    /// instance.
    /// </para>
    /// </remarks>
    /// <typeparam name="T">The type of the object to return.</typeparam>
    /// <returns>The instance of the object.</returns>
    /// <exception cref="Spring.Objects.Factory.NoSuchObjectDefinitionException">
    /// If there's no such object definition.
    /// </exception>
    /// <exception cref="Spring.Objects.Factory.ObjectDefinitionStoreException">
    /// If there is more than a single object of the requested type defined in the factory.
    /// </exception>
    /// <exception cref="Spring.Objects.ObjectsException">
    /// If the object could not be created.
    /// </exception>
    public abstract T GetObject<T>();

    /// <summary>
    /// Return an instance (possibly shared or independent) of the given object name.
    /// </summary>
    /// <remarks>
    /// <para>
    /// This method allows an object factory to be used as a replacement for the
    /// Singleton or Prototype design pattern.
    /// </para>
    /// <para>
    /// Note that callers should retain references to returned objects. There is no
    /// guarantee that this method will be implemented to be efficient. For example,
    /// it may be synchronized, or may need to run an RDBMS query.
    /// </para>
    /// <para>
    /// Will ask the parent factory if the object cannot be found in this factory
    /// instance.
    /// </para>
    /// </remarks>
    /// <typeparam name="T">The type of the object to return.</typeparam>
    /// <param name="name">The name of the object to return.</param>
    /// <returns>The instance of the object.</returns>
    /// <exception cref="Spring.Objects.Factory.NoSuchObjectDefinitionException">
    /// If there's no such object definition.
    /// </exception>
    /// <exception cref="Spring.Objects.Factory.ObjectNotOfRequiredTypeException">
    /// If the object is not of the required type.
    /// </exception>
    /// <exception cref="Spring.Objects.ObjectsException">
    /// If the object could not be created.
    /// </exception>
    public T GetObject<T>(string name)
    {
        return (T) GetObject(name);
    }

    /// <summary>
    /// Return an instance (possibly shared or independent) of the given object name.
    /// </summary>
    /// <seealso cref="Spring.Objects.Factory.IObjectFactory.GetObject(string, Type)"/>
    public object GetObject(string name, Type requiredType)
    {
        return GetObjectInternal(name, requiredType, null, false);
    }

    /// <summary>
    /// Return an instance (possibly shared or independent) of the given object name.
    /// </summary>
    /// <remarks>
    /// <p>
    /// This method allows an object factory to be used as a replacement for the
    /// Singleton or Prototype design pattern.
    /// </p>
    /// <p>
    /// Note that callers should retain references to returned objects. There is no
    /// guarantee that this method will be implemented to be efficient. For example,
    /// it may be synchronized, or may need to run an RDBMS query.
    /// </p>
    /// <p>
    /// Will ask the parent factory if the object cannot be found in this factory
    /// instance.
    /// </p>
    /// </remarks>
    /// <param name="name">The name of the object to return.</param>
    /// <param name="arguments">
    /// The arguments to use if creating a prototype using explicit arguments to
    /// a static factory method. If there is no factory method and the
    /// arguments are not null, then match the argument values by type and
    /// call the object's constructor.
    /// </param>
    /// <returns>The instance of the object.</returns>
    /// <exception cref="Spring.Objects.Factory.NoSuchObjectDefinitionException">
    /// If there's no such object definition.
    /// </exception>
    /// <exception cref="Spring.Objects.ObjectsException">
    /// If the object could not be created.
    /// </exception>
    /// <exception cref="System.ArgumentNullException">
    /// If the supplied <paramref name="name"/> is <see langword="null"/>.
    /// </exception>
    public object GetObject(string name, object[] arguments)
    {
        return GetObjectInternal(name, null, arguments, false);

        //            string objectName = TransformedObjectName(name);
        //            object instance = null;
        //
        //            // check if object definition exists
        //            RootObjectDefinition mergedObjectDefinition = null;
        //            mergedObjectDefinition = GetMergedObjectDefinition(objectName, false);
        //            if (mergedObjectDefinition == null)
        //            {
        //                if (ParentObjectFactory != null)
        //                {
        //                    return ParentObjectFactory.GetObject(name, arguments);
        //                }
        //                throw new NoSuchObjectDefinitionException(name, "Cannot find definition for object [" + name + "]");
        //            }
        //
        //            // Override constructor values and configure as a prototype
        //            RootObjectDefinition tmpObjectDefinition = new RootObjectDefinition(mergedObjectDefinition);
        //            tmpObjectDefinition.ConstructorArgumentValues = null;
        //            tmpObjectDefinition.IsSingleton = false;
        //
        //            // create a new instance...
        //            instance = CreateObject(name, tmpObjectDefinition, arguments);
        //
        //            return GetObjectForInstance(name, instance);
    }

    /// <summary>
    /// Return an instance (possibly shared or independent) of the given object name,
    /// optionally injecting dependencies.
    /// </summary>
    /// <param name="name">The name of the object to return.</param>
    /// <param name="requiredType">
    /// The <see cref="System.Type"/> the object may match. Can be an interface or
    /// superclass of the actual class. For example, if the value is the
    /// <see cref="System.Object"/> class, this method will succeed whatever the
    /// class of the returned instance.
    /// </param>
    /// <param name="arguments">
    /// The arguments to use if creating a prototype using explicit arguments to
    /// a <see lang="static"/> factory method. If there is no factory method and the
    /// supplied <paramref name="arguments"/> array is not <see lang="null"/>, then
    /// match the argument values by type and call the object's constructor.
    /// </param>
    /// <param name="suppressConfigure">whether to inject dependencies or not.</param>
    /// <returns>The instance of the object.</returns>
    /// <exception cref="Spring.Objects.Factory.NoSuchObjectDefinitionException">
    /// If there's no such object definition.
    /// </exception>
    /// <exception cref="Spring.Objects.ObjectsException">
    /// If the object could not be created.
    /// </exception>
    /// <exception cref="Spring.Objects.Factory.ObjectNotOfRequiredTypeException">
    /// If the object is not of the required type.
    /// </exception>
    /// <exception cref="System.ArgumentNullException">
    /// If the supplied <paramref name="name"/> is <see langword="null"/>.
    /// </exception>
    /// <seealso cref="Spring.Objects.Factory.IObjectFactory.CreateObject(string, Type, object[])"/>
    /// <seealso cref="Spring.Objects.Factory.IObjectFactory.GetObject(string, Type, object[])"/>
    protected object GetObjectInternal(string name, Type requiredType, object[] arguments, bool suppressConfigure)
    {
        object monitor = new object();
        const int indent = 3;
        bool hasErrors = false;
        ThreadCreations creations = null;
        var isDebugEnabled = log.IsEnabled(LogLevel.Debug);

        try
        {
            string objectName = TransformedObjectName(name);
            Interlocked.Increment(ref nestingCount);

            if (isDebugEnabled)
            {
                log.LogDebug("{Indent}GetObjectInternal: obtaining instance for name {Name} => canonical name {CanonicalName}", new string(' ', nestingCount * indent), name, objectName);
            }

            object instance;

            // those are cases, where singleton cache can be used
            if (arguments == null && !suppressConfigure)
            {
                // eagerly check singleton cache for manually registered singletons...
                object sharedInstance = GetSingleton(objectName);
                if (sharedInstance != null)
                {
                    if (isDebugEnabled)
                    {
                        if (IsSingletonCurrentlyInCreation(objectName))
                        {
                            log.LogDebug("Returning eagerly cached instance of singleton object '{ObjectName}' " +
                                         "that is not fully initialized yet - a consequence of a circular reference", objectName);
                        }
                        else
                        {
                            log.LogDebug("Returning cached instance of singleton object '{ObjectName}'.", objectName);
                        }
                    }

                    instance = GetObjectForInstance(sharedInstance, name, objectName, null);
                    return EnsureObjectIsOfRequiredType(name, instance, requiredType);
                }
            }

            // from here on something can be made
            creations = ThreadCreations.Enter();

            var set = prototypesInCreation.Value;
            if (set.Contains(name))
            {
                throw new ObjectCurrentlyInCreationException(name);
            }

            if (!suppressConfigure)
            {
                MarkObjectAsCreated(objectName);
            }

            // check if object definition exists
            var mergedObjectDefinition = GetMergedObjectDefinition(objectName, false);
            if (mergedObjectDefinition == null)
            {
                if (ParentObjectFactory != null)
                {
                    return ParentObjectFactory.GetObject(name, requiredType, arguments);
                }

                throw new NoSuchObjectDefinitionException(name, "Cannot find definition for object [" + name + "]");
            }

            // arguments and suppressConfigure make a prototype of a singleton, too
            bool isPrototype = !mergedObjectDefinition.IsSingleton;

            if (arguments != null || suppressConfigure)
            {
                // Clone ObjectDefinition
                mergedObjectDefinition = CreateRootObjectDefinition(mergedObjectDefinition);
                mergedObjectDefinition.IsSingleton = false;
                if (arguments != null)
                {
                    // Override constructor values and configure as a prototype if arguments are specified
                    mergedObjectDefinition.ConstructorArgumentValues = null;
                }
            }

            CheckMergedObjectDefinition(mergedObjectDefinition, objectName, requiredType, arguments);

            // return IObjectDefinition instance itself for an abstract object-definition
            if (mergedObjectDefinition.IsAbstract)
            {
                instance = mergedObjectDefinition;
            }
            else if (mergedObjectDefinition.IsSingleton)
            {
                // create object instance...
                object sharedInstance = CreateAndCacheSingletonInstance(objectName, mergedObjectDefinition, arguments);
                instance = GetObjectForInstance(sharedInstance, name, objectName, mergedObjectDefinition);
            }
            else
            {
                // it's a prototype, so create a new instance...
                set.Add(name);
                try
                {
                    instance = InstantiateObject(name, mergedObjectDefinition, arguments, true, suppressConfigure);

                    // As for a singleton, a factory object gives what it makes, unless it is asked for itself. A factory
                    // that was not configured can't make anything yet.
                    if (instance is IFactoryObject && isPrototype && !suppressConfigure)
                    {
                        instance = GetObjectForInstance(instance, name, objectName, mergedObjectDefinition);
                    }
                }
                finally
                {
                    if (!set.Remove(name))
                    {
                        ThrowNotCurrentlyInCreation(name);
                    }
                }
            }

            try
            {
                RegisterDisposableObjectIfNecessary(name, instance, mergedObjectDefinition);
            }
            catch (ObjectDefinitionValidationException ex)
            {
                throw new ObjectCreationException(mergedObjectDefinition.ResourceDescription, name, "Invalid destruction signature", ex);
            }

            return EnsureObjectIsOfRequiredType(name, instance, requiredType);
        }
        catch (Exception ex)
        {
            lock (monitor)
            {
                if (nestingCount > 0)
                {
                    nestingCount--;
                }
            }

            CleanupAfterObjectCreationFailure(name);

            hasErrors = true;
            if (log.IsEnabled(LogLevel.Error) && !CreationMonitor.IsGivenUp(ex))
            {
                log.LogError("{Indent}GetObjectInternal: error obtaining object {Name}", new string(' ', nestingCount * indent), name);
            }

            throw;
        }
        finally
        {
            try
            {
                if (!hasErrors)
                {
                    lock (monitor)
                    {
                        if (nestingCount > 0)
                        {
                            nestingCount--;
                        }
                    }

                    if (isDebugEnabled)
                    {
                        log.LogDebug("{Indent}GetObjectInternal: returning instance for objectname {Name}", new string(' ', nestingCount * indent), name);
                    }
                }
            }
            finally
            {
                // in a finally of its own, so that nothing the logging throws keeps the thread in the creation for good;
                // last, because a factory object is asked for its product before
                creations?.Dispose();
            }
        }
    }

    /// <summary>
    /// Hook called after each object has been created, so that a derived factory can
    /// track it for destruction.
    /// </summary>
    /// <remarks>
    /// The base implementation acts on singletons only, and only validates the destroy method of the
    /// object, so that an invalid one fails the creation of the object rather than the shutdown of the factory, and resolves an
    /// inferred one. It keeps no reference to the instance: this factory destroys its singletons in
    /// <see cref="DestroySingleton"/> (called from <see cref="Dispose"/>), which builds the
    /// destruction adapter at that point.
    /// </remarks>
    /// <param name="name">The name of the object.</param>
    /// <param name="instance">The created instance.</param>
    /// <param name="od">The merged definition of the object.</param>
    /// <exception cref="ObjectDefinitionValidationException">
    /// The destroy method of the object has a signature that is not supported.
    /// </exception>
    protected virtual void RegisterDisposableObjectIfNecessary(string name, object instance, RootObjectDefinition od)
    {
        if (od.IsSingleton && RequiresDestruction(instance, od))
        {
            // the adapter validates the destroy method in its constructor; it isn't kept
            _ = new DisposableObjectAdapter(instance, name, od, objectPostProcessors);
        }
    }

    /// <summary>
    /// Requireses the destruction.
    /// </summary>
    /// <param name="instance">The instance to check.</param>
    /// <param name="od">The corresponding instance definition.</param>
    /// <returns>
    /// Boolean indicating whether destruction is required.
    /// </returns>
    protected internal bool RequiresDestruction(object instance, RootObjectDefinition od)
    {
        return (instance != null &&
                (instance is IDisposable || od.DestroyMethodName != null || HasDestructionAwareObjectPostProcessors));
    }

    private int nestingCount;

    /// <summary>
    /// Checks, if the passed instance is of the required type.
    /// </summary>
    /// <param name="name">the name of the object</param>
    /// <param name="instance">the actual instance</param>
    /// <param name="requiredType">the type contract the given instance must adhere.</param>
    /// <returns>the object instance passed in via <paramref name="instance"/>(for more fluent usage)</returns>
    /// <exception cref="ObjectNotOfRequiredTypeException">
    /// if <paramref name="instance"/> is null or not assignable to <paramref name="requiredType"/>.
    /// </exception>
    private object EnsureObjectIsOfRequiredType(string name, object instance, Type requiredType)
    {
        // check that any required type matches the type of the actual object instance...
        if (requiredType != null && instance != null && !requiredType.IsAssignableFrom(instance.GetType()))
        {
            throw new ObjectNotOfRequiredTypeException(name, requiredType, instance);
        }

        return instance;
    }

    /// <summary>
    /// Creates a singleton instance for the specified object name and definition.
    /// </summary>
    /// <param name="objectName">
    /// The object name (will be used as the key in the singleton cache key).
    /// </param>
    /// <param name="objectDefinition">The object definition.</param>
    /// <param name="arguments">
    /// The arguments to use if creating a prototype using explicit arguments to
    /// a static factory method. If there is no factory method and the
    /// arguments are not null, then match the argument values by type and
    /// call the object's constructor.
    /// </param>
    /// <returns>The created object instance.</returns>
    protected virtual object CreateAndCacheSingletonInstance(string objectName,
        RootObjectDefinition objectDefinition,
        object[] arguments)
    {
        SingletonSlot slot = GetSingletonSlot(objectName);
        bool lockTaken = false;
        object sharedInstance;

        // left after the slot, so that other threads that ask for the name don't wait while a singleton is destroyed
        using ThreadCreations creations = ThreadCreations.Enter();

        // one that the thread has to destroy is not made again while the thread is still making what needs it
        if (creations.Find(this, objectName) is { } left)
        {
            return left.Instance;
        }

        try
        {
            CreationMonitor.Enter(slot, ref lockTaken);
            sharedInstance = slot.Current;
            if (sharedInstance == null)
            {
                log.LogDebug("Creating shared instance of singleton object '{ObjectName}'", objectName);

                // The definition the caller has can be from before the name got another one. The current one is used then,
                // unless it is no singleton of the same scope any more: a derived factory chooses the cache by the scope
                // of the caller's definition. Such an instance, and one whose definition is replaced while it is made,
                // is not kept.
                bool keep = true;
                int replaced = slot.Replaced;
                int madeFrom = 0;
                if (replaced != 0 && GetObjectDefinition(objectName, true) is { } od)
                {
                    RootObjectDefinition current = MergeObjectDefinition(objectName, od);
                    keep = current.IsSingleton && !current.IsAbstract
                                               && string.Equals(current.Scope, objectDefinition.Scope, StringComparison.OrdinalIgnoreCase);
                    if (keep)
                    {
                        objectDefinition = current;
                        madeFrom = replaced;
                    }
                }

                BeforeSingletonCreation(objectName);
                lock (singletonCache)
                {
                    slot.Creator = Environment.CurrentManagedThreadId;
                    slot.MadeFrom = madeFrom;
                }

                try
                {
                    CreationMonitor.BeginCreation(slot);
                    try
                    {
                        sharedInstance = InstantiateObject(objectName, objectDefinition, arguments, true, false);
                    }
                    finally
                    {
                        CreationMonitor.EndCreation(slot);
                        AfterSingletonCreation(objectName);
                    }

                    AddSingleton(objectName, sharedInstance);

                    // one lock for the end of the creation and for what Dispose and DestroySingleton ask of it
                    ThreadCreations.LeftSingleton leftToThread = null;
                    lock (singletonCache)
                    {
                        // what comes after one that the thread has to destroy can use it, so it is destroyed as well
                        if (slot.DestroyWhenCreated || creations.HasSingletonOf(this))
                        {
                            keep = false;
                            // what AddSingleton has put there, which a derived factory can have wrapped
                            leftToThread = TakeOut(objectName, slot, singletonCache[objectName] ?? sharedInstance, objectDefinition);
                        }
                        else
                        {
                            keep = keep && !slot.NotToBeKept && slot.Replaced == replaced;
                            if (keep)
                            {
                                slot.Finish();
                            }
                            else
                            {
                                SetAside(objectName, slot, objectDefinition);
                            }
                        }

                        slot.EndCreation();
                    }

                    // with the slot still held, so that what depends on it is not made from a singleton that comes after it
                    if (leftToThread != null)
                    {
                        LeaveToCurrentThread(creations, leftToThread);
                    }
                }
                finally
                {
                    // still set when the creation failed
                    if (slot.Creator != 0)
                    {
                        lock (singletonCache)
                        {
                            slot.EndCreation();
                        }
                    }
                }

                // not in the lock: the logger can be an object that this factory makes
                if (keep)
                {
                    log.LogDebug("Cached shared instance of singleton object '{ObjectName}'", objectName);
                }
            }
        }
        finally
        {
            if (lockTaken)
            {
                Monitor.Exit(slot);
            }
        }

        return sharedInstance;
    }

    /// <summary>
    /// Takes a singleton that the current thread has to destroy out of the cache. Called in the lock on
    /// <see cref="singletonCache"/>.
    /// </summary>
    private ThreadCreations.LeftSingleton TakeOut(string name, SingletonSlot slot, object instance, RootObjectDefinition definition)
    {
        factoryObjectProductCache.TryGetValue(name, out object product);
        RemoveFromCache(name, slot);
        return new ThreadCreations.LeftSingleton(this, name, instance, definition) { Product = product };
    }

    /// <summary>
    /// Leaves a singleton to the current thread, which made it, with those that depend on it.
    /// </summary>
    private void LeaveToCurrentThread(ThreadCreations creations, ThreadCreations.LeftSingleton singleton)
    {
        var inOrderOfDestruction = new List<ThreadCreations.LeftSingleton>();
        TakeDependants(creations, singleton.Name, inOrderOfDestruction);
        inOrderOfDestruction.Add(singleton);
        creations.Add(inOrderOfDestruction);
    }

    /// <summary>
    /// Takes the singletons that depend on the named one, out of the cache or from what was left to the current thread
    /// before, and lists them so that each comes before what it depends on.
    /// </summary>
    private void TakeDependants(ThreadCreations creations, string name, List<ThreadCreations.LeftSingleton> inOrderOfDestruction)
    {
        // Nothing is thrown from here: the caller has taken objects out of the cache that are not destroyed yet.
        IList<string> dependants;
        try
        {
            dependants = GetNamesOfDependants(name);
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Cannot tell what depends on object '{ObjectName}'", name);
            return;
        }

        foreach (string dependant in dependants)
        {
            // one that the thread has already goes before what it depends on
            ThreadCreations.LeftSingleton singleton = creations.Take(this, dependant);
            if (singleton == null)
            {
                RootObjectDefinition definition;
                try
                {
                    // read first, so that an object whose definition cannot be read stays in the cache
                    definition = GetMergedObjectDefinition(dependant, true);
                }
                catch (Exception ex)
                {
                    log.LogError(ex, "Cannot read the definition of object '{ObjectName}' to destroy it", dependant);
                    continue;
                }

                SingletonSlot slot = GetSingletonSlot(dependant);
                lock (singletonCache)
                {
                    // what is being created stays: the disposal has marked it, or it was not there for the disposal
                    if (slot.Creator == 0 && singletonCache[dependant] is { } instance)
                    {
                        singleton = TakeOut(dependant, slot, instance, definition);
                    }
                }
            }

            if (singleton != null)
            {
                TakeDependants(creations, dependant, inOrderOfDestruction);
                inOrderOfDestruction.Add(singleton);
            }
        }
    }

    /// <summary>
    /// Destroys a singleton that was left to the thread that created it. What depends on it is left apart.
    /// </summary>
    /// <remarks>
    /// Without <see cref="destructionLock"/>, also for what the destruction of the object destroys: the thread that has
    /// the lock can wait for this one, directly or through a lock that the factory does not know of.
    /// </remarks>
    private void DestroyLeftSingleton(string name, object instance, RootObjectDefinition definition)
    {
        AbstractObjectFactory outer = t_destroyingWithoutLock;
        t_destroyingWithoutLock = this;
        try
        {
            DestroyWithDefinition(name, instance, definition, true);
        }
        finally
        {
            t_destroyingWithoutLock = outer;
        }
    }

    // destroys an object that is not in the cache any more, with the definition it was made from
    private void DestroyWithDefinition(string name, object instance, RootObjectDefinition definition, bool dependantsTaken)
    {
        (object Instance, RootObjectDefinition Definition, bool DependantsTaken) outer = t_destroyingWith;
        t_destroyingWith = (instance, definition, dependantsTaken);
        try
        {
            DestroyObject(name, instance);
        }
        finally
        {
            t_destroyingWith = outer;
        }
    }

    /// <summary>
    /// Injects dependencies into the supplied <paramref name="target"/> instance
    /// using the named object definition.
    /// </summary>
    /// <seealso cref="Spring.Objects.Factory.IObjectFactory.ConfigureObject(object, string)"/>
    public abstract object ConfigureObject(object target, string name);

    /// <summary>
    /// Injects dependencies into the supplied <paramref name="target"/> instance
    /// using the supplied <paramref name="definition"/>.
    /// </summary>
    /// <seealso cref="Spring.Objects.Factory.IObjectFactory.ConfigureObject(object, string)"/>
    public abstract object ConfigureObject(object target, string name, IObjectDefinition definition);

    /// <summary>
    /// Destroy all cached singletons in this factory.
    /// </summary>
    /// <remarks>
    /// A singleton that is being created, also by the calling thread, is not waited for. The thread that creates it
    /// destroys it, and what depends on it, when it has made everything it is making, so GetObject can return an object
    /// that is already destroyed, and what the thread finishes in this factory after the first of those is destroyed
    /// with it. One whose creation starts during this call can be left in the factory, until it is disposed again.
    /// </remarks>
    public virtual void Dispose()
    {
        log.LogDebug("Destroying singletons in factory [{Factory}].", this);

        UnderDestructionLock(() =>
        {
            prototypesInCreation.Dispose();

            // what is being created is left to the thread that creates it, see DestroySingleton
            AbstractObjectFactory outer = t_disposing;
            t_disposing = this;
            try
            {
                ArrayList names;
                List<string> notCachedYet;
                lock (singletonCache)
                {
                    names = new ArrayList(singletonCache.Keys);
                    // what is being created and has not put anything into the cache, so it is not among the names
                    notCachedYet = singletonSlots
                        .Where(slot => slot.Value.Creator != 0 && !singletonCache.Contains(slot.Key))
                        .Select(slot => slot.Key)
                        .ToList();
                }

                // first those that are not in the cache, which can use those that are
                DestroyReplacedSingletons();

                // in reverse order, so that an object is destroyed before those that were there when it was created
                names.Reverse();
                // those last, because what is destroyed before them can ask for them
                names.AddRange(notCachedYet);
                foreach (string name in names)
                {
                    DestroySingleton(name);
                }

                // those that were set aside since
                DestroyReplacedSingletons();
            }
            finally
            {
                t_disposing = outer;
            }
        });
    }

    // destroys the singletons that were set aside, see replacedSingletons
    private void DestroyReplacedSingletons()
    {
        (string Name, object Instance, RootObjectDefinition Definition)[] replaced;
        lock (singletonCache)
        {
            replaced = replacedSingletons.ToArray();
            replacedSingletons.Clear();
        }

        for (int i = replaced.Length - 1; i >= 0; i--)
        {
            DestroyWithDefinition(replaced[i].Name, replaced[i].Instance, replaced[i].Definition, false);
        }
    }

    /// <summary>
    /// Destroys under <see cref="destructionLock"/>, and lets <see cref="CreationMonitor"/> know which thread has it.
    /// </summary>
    private protected void UnderDestructionLock(Action destroy)
    {
        // see DestroyLeftSingleton
        if (ReferenceEquals(t_destroyingWithoutLock, this))
        {
            destroy();
            return;
        }

        // a thread that has the lock already is recorded, until it leaves the lock for good
        bool outermost = !Monitor.IsEntered(destructionLock);
        bool lockTaken = false;
        try
        {
            CreationMonitor.Enter(destructionLock, ref lockTaken);
            if (outermost)
            {
                CreationMonitor.BeginCreation(destructionLock);
            }

            destroy();
        }
        finally
        {
            if (lockTaken)
            {
                if (outermost)
                {
                    CreationMonitor.EndCreation(destructionLock);
                }

                Monitor.Exit(destructionLock);
            }
        }
    }

    /// <summary>
    /// Ignore the given dependency type for autowiring
    /// </summary>
    /// <seealso cref="Spring.Objects.Factory.Config.IConfigurableObjectFactory.IgnoreDependencyType"/>.
    public void IgnoreDependencyType(Type type)
    {
        IgnoredDependencyTypes.Add(type);
    }

    /// <summary>
    /// Determines whether the specified object name is currently in creation..
    /// </summary>
    /// <param name="objectName">Name of the object.</param>
    /// <returns>
    /// 	<c>true</c> if the specified object name is currently in creation; otherwise, <c>false</c>.
    /// </returns>
    public bool IsCurrentlyInCreation(string objectName)
    {
        return IsSingletonCurrentlyInCreation(objectName) || IsPrototypeCurrentlyInCreation(objectName);
    }

    /// <summary>
    /// Gets an object, unless the caller has to create it.
    /// </summary>
    /// <remarks>
    /// The caller has to when the current thread is creating this object already. It also has to when another thread
    /// creates it and waits, directly or not, for one that the current thread creates: both would wait for ever.
    /// </remarks>
    /// <param name="objectName">The name of the object.</param>
    /// <param name="requestedName">The name to ask for: the name of the object, or that with the prefix for the factory itself.</param>
    /// <param name="instance">The object, or <c>null</c> when the caller has to create it.</param>
    /// <returns><c>true</c> if there is an object; <c>false</c> if the caller has to create it.</returns>
    internal bool TryGetObjectOrLetCallerCreate(string objectName, string requestedName, out object instance)
    {
        instance = null;
        string canonicalName = TransformedObjectName(objectName);
        if (IsInCreationByCurrentThread(canonicalName))
        {
            return false;
        }

        CreationMonitor.Attempt attempt = CreationMonitor.BeginAttempt(GetSingletonSlot(canonicalName));
        try
        {
            instance = GetObject(requestedName);
            return true;
        }
        catch (Exception ex) when (attempt.GaveUp(ex))
        {
            return false;
        }
        finally
        {
            CreationMonitor.EndAttempt(attempt);
        }
    }

    private bool IsInCreationByCurrentThread(string canonicalName)
    {
        if (singletonsInCreation.TryGetValue(canonicalName, out int creator) && creator == Environment.CurrentManagedThreadId)
        {
            return true;
        }

        // a prototype is in this set under the name it was asked for: an alias, or a name with the prefix for the factory
        HashSet<string> prototypes = prototypesInCreation.Value;
        if (prototypes.Count == 0)
        {
            return false;
        }

        if (IsRequested(canonicalName))
        {
            return true;
        }

        lock (aliases)
        {
            foreach (string alias in aliases)
            {
                if (string.Compare(aliasMap[alias], canonicalName, !IsCaseSensitive) == 0 && IsRequested(alias))
                {
                    return true;
                }
            }
        }

        return false;

        bool IsRequested(string name) => prototypes.Contains(name) || prototypes.Contains(ObjectFactoryUtils.BuildFactoryObjectName(name));
    }

    private static void ThrowNotCurrentlyInCreation(string name)
    {
        throw new InvalidOperationException("Singleton " + name + " isn't currently in creation.");
    }

    private bool IsPrototypeCurrentlyInCreation(string name)
    {
        return prototypesInCreation.Value.Contains(name);
    }

    private void AfterSingletonCreation(string name)
    {
        if (!singletonsInCreation.TryRemove(name, out _))
        {
            throw new InvalidOperationException("Singleton " + name + " isn't currently in creation.");
        }
    }

    private void BeforeSingletonCreation(string name)
    {
        if (!singletonsInCreation.TryAdd(name, Environment.CurrentManagedThreadId))
        {
            throw new ObjectCurrentlyInCreationException(name);
        }
    }

    private bool IsSingletonCurrentlyInCreation(string name)
    {
        return singletonsInCreation.ContainsKey(name);
    }

    /// <summary>
    /// Add a String resolver for embedded values such as annotation attributes.
    /// </summary>
    /// <param name="valueResolver">the String resolver to apply to embedded values</param>
    public void AddEmbeddedValueResolver(IStringValueResolver valueResolver)
    {
        embeddedValueResolvers.Add(valueResolver);
    }

    /// <summary>
    /// Resolve the given embedded value, e.g. an annotation attribute.
    /// </summary>
    /// <param name="value">the value to resolve</param>
    /// <returns>the resolved value (may be the original value as-is)</returns>
    public string ResolveEmbeddedValue(string value)
    {
        string result = value;
        foreach (IStringValueResolver resolver in embeddedValueResolvers)
        {
            result = resolver.ParseAndResolveVariables(result);
        }

        return result;
    }

    /// <summary>
    /// Add a new <see cref="Spring.Objects.Factory.Config.IObjectPostProcessor"/>
    /// that will get applied to objects created by this factory.
    /// </summary>
    /// <param name="objectPostProcessor">
    /// The <see cref="Spring.Objects.Factory.Config.IObjectPostProcessor"/>
    /// to register.
    /// </param>
    /// <seealso cref="Spring.Objects.Factory.Config.IConfigurableObjectFactory.AddObjectPostProcessor"/>.
    public void AddObjectPostProcessor(IObjectPostProcessor objectPostProcessor)
    {
        if (objectPostProcessor is IObjectFactoryAware)
        {
            ((IObjectFactoryAware) objectPostProcessor).ObjectFactory = this;
        }

        // ensure the same instance doesn't get registered twice
        if (!objectPostProcessors.Contains(objectPostProcessor))
        {
            objectPostProcessors.Add(objectPostProcessor);
        }

        if (typeof(IInstantiationAwareObjectPostProcessor).IsInstanceOfType(objectPostProcessor))
        {
            hasInstantiationAwareObjectPostProcessors = true;
        }

        if (typeof(IDestructionAwareObjectPostProcessor).IsInstanceOfType(objectPostProcessor))
        {
            hasDestructionAwareObjectPostProcessors = true;
        }
    }

    /// <summary>
    /// Returns the current number of registered
    /// <see cref="Spring.Objects.Factory.Config.IObjectPostProcessor"/>s.
    /// </summary>
    /// <value>
    /// The current number of registered
    /// <see cref="Spring.Objects.Factory.Config.IObjectPostProcessor"/>s.
    /// </value>
    /// <seealso cref="Spring.Objects.Factory.Config.IConfigurableObjectFactory.ObjectPostProcessorCount"/>.
    public int ObjectPostProcessorCount => objectPostProcessors.Count;

    /// <summary>
    /// Given an object name, create an alias.
    /// </summary>
    /// <seealso cref="Spring.Objects.Factory.Config.IConfigurableObjectFactory.RegisterAlias"/>.
    public void RegisterAlias(string name, string alias)
    {
        AssertUtils.ArgumentHasText(name, "The object name must not be empty.");
        AssertUtils.ArgumentHasText(alias, "The alias must not be empty.");

        if (name == alias)
        {
            log.LogDebug("Ignoring attempt to Register alias '{Alias}' for object with name '{ObjectName}' because name and alias would be the same value.", alias, name);

            return;
        }

        log.LogDebug("Registering alias '{Alias}' for object with name '{ObjectName}'.", alias, name);

        lock (aliases)
        {
            if (aliasMap.TryGetValue(alias, out string registeredName))
            {
                throw new ObjectDefinitionStoreException(
                    $"Cannot register alias '{alias}' for object with name '{name}': it's already registered for object name '{registeredName}'.");
            }

            aliasMap[alias] = name;
            aliases.Add(alias);
        }
    }

    /// <summary>
    /// Register the given custom <see cref="System.ComponentModel.TypeConverter"/>
    /// for all properties of the given <see cref="System.Type"/>.
    /// </summary>
    /// <seealso cref="Spring.Objects.Factory.Config.IConfigurableObjectFactory.RegisterCustomConverter"/>.
    public void RegisterCustomConverter(Type requiredType, TypeConverter converter)
    {
        AssertUtils.ArgumentNotNull(requiredType, "requiredType");
        TypeConverterRegistry.RegisterConverter(requiredType, converter);
    }

    /// <summary>
    /// Register the given existing object as singleton in the object factory,
    /// under the given object name.
    /// </summary>
    /// <seealso cref="Spring.Objects.Factory.Config.ISingletonObjectRegistry.RegisterSingleton"/>.
    public virtual void RegisterSingleton(string name, object singletonObject)
    {
        AssertUtils.ArgumentHasText(name, "name", "The singleton object cannot be registered under an empty name.");
        SingletonSlot slot = GetSingletonSlot(name);
        bool lockTaken = false;
        try
        {
            CreationMonitor.Enter(slot, ref lockTaken);
            object oldObject = slot.Current;
            if (oldObject != null)
            {
                throw new ObjectDefinitionStoreException(
                    $"Could not register object [{singletonObject}] under object name '{name}': there's already object [{oldObject}] bound.");
            }

            AddSingleton(name, singletonObject);
            if (!IsSingletonCurrentlyInCreation(name))
            {
                FinishSingleton(slot);
            }
        }
        finally
        {
            if (lockTaken)
            {
                Monitor.Exit(slot);
            }
        }
    }

    /// <summary>
    /// Does this object factory contains a singleton instance with the
    /// supplied <paramref name="name"/>?
    /// </summary>
    /// <seealso cref="Spring.Objects.Factory.Config.ISingletonObjectRegistry.ContainsSingleton(string)"/>
    public bool ContainsSingleton(string name)
    {
        AssertUtils.ArgumentHasText(name, "name");
        return GetCachedSingleton(name) != null;
    }

    /// <summary>
    /// Gets the names of singleton objects registered in this registry.
    /// </summary>
    /// <value>The list of names as String array (never <code>null</code>).</value>
    /// <remarks>
    /// 	<para>
    /// Only checks already instantiated singletons; does not return names
    /// for singleton instance definitions which have not been instantiated yet.
    /// </para>
    /// 	<para>
    /// The main purpose of this method is to check manually registered singletons
    /// <see cref="RegisterSingleton"/>. Can also be used to check which
    /// singletons defined by an object definition have already been created.
    /// </para>
    /// </remarks>
    /// <see cref="RegisterSingleton"/>
    /// <see cref="IObjectDefinitionRegistry.GetObjectDefinitionNames()"/>
    /// <see cref="IListableObjectFactory.GetObjectDefinitionNames()"/>
    public IList<string> SingletonNames
    {
        get
        {
            lock (singletonCache)
            {
                return registeredSingletons.ToArray();
            }
        }
    }

    /// <summary>
    /// Gets the number of singleton beans registered in this registry.
    /// </summary>
    /// <value>The number of singleton objects.</value>
    /// <remarks>
    /// 	<para>
    /// Only checks already instantiated singletons; does not count
    /// singleton object definitions which have not been instantiated yet.
    /// </para>
    /// 	<para>
    /// The main purpose of this method is to check manually registered singletons
    /// <see cref="RegisterSingleton"/>.  Can also be used to count the number of
    /// singletons defined by an object definition that have already been created.
    /// </para>
    /// </remarks>
    /// <see cref="RegisterSingleton"/>
    /// <see cref="Spring.Objects.Factory.Support.IObjectDefinitionRegistry.ObjectDefinitionCount"/>
    /// <see cref="Spring.Objects.Factory.IListableObjectFactory.ObjectDefinitionCount"/>
    public int SingletonCount
    {
        get
        {
            lock (singletonCache)
            {
                return registeredSingletons.Count;
            }
        }
    }

    /// <summary>
    /// Tries to find a cached object for the specified name.
    /// </summary>
    /// <param name="objectName">Teh object name to look for.</param>
    /// <returns>The cached object if found, <see langword="null"/> otherwise.</returns>
    public virtual object GetSingleton(string objectName)
    {
        return GetCachedSingleton(objectName);
    }

    private object GetCachedSingleton(string name)
    {
        SingletonSlot slot = GetSingletonSlot(name);
        object finished = slot.Finished;
        if (finished != null)
        {
            return finished;
        }

        // Another thread can be creating the object, and has put it into the cache already. The lock waits for its end.
        bool lockTaken = false;
        try
        {
            CreationMonitor.Enter(slot, ref lockTaken);
            return slot.Current;
        }
        finally
        {
            if (lockTaken)
            {
                Monitor.Exit(slot);
            }
        }
    }

    /// <summary>
    /// The definition to destroy an object with: the merged definition of its name, and for a singleton that was not
    /// kept the one it was made from.
    /// </summary>
    private protected RootObjectDefinition GetDefinitionForDestruction(string name, object instance)
    {
        (object Instance, RootObjectDefinition Definition, bool DependantsTaken) own = t_destroyingWith;
        return own.Instance != null && ReferenceEquals(own.Instance, instance)
            ? own.Definition
            : GetMergedObjectDefinition(name, true);
    }

    // call in the lock on singletonCache
    private void SetAside(string name, SingletonSlot slot, RootObjectDefinition definition)
    {
        // what AddSingleton has put there, which a derived factory can have wrapped
        object cached = singletonCache[name];
        if (cached != null)
        {
            RemoveFromCache(name, slot);
            replacedSingletons.Add((name, cached, definition));
        }
    }

    // call in the lock on singletonCache
    private void RemoveFromCache(string name, SingletonSlot slot)
    {
        singletonCache.Remove(name);
        registeredSingletons.Remove(name);
        slot.Set(null);
        factoryObjectProductCache.TryRemove(name, out _);
    }

    /// <summary>
    /// Lets all threads read what the cache has for a singleton without the lock of that singleton, which the caller has.
    /// </summary>
    private void FinishSingleton(SingletonSlot slot)
    {
        lock (singletonCache)
        {
            slot.Finish();
        }
    }

    /// <summary>
    /// Does nothing.
    /// </summary>
    /// <remarks>
    /// The factory never disposed the objects registered here: singletons are destroyed by
    /// <see cref="DestroySingleton"/>, and the registered instances were only kept alive, which
    /// pinned destroyed singletons for the lifetime of the factory.
    /// </remarks>
    /// <param name="objectName">Name of the instance.</param>
    /// <param name="instance">The instance.</param>
    [Obsolete("The factory never disposed objects registered here; singletons are destroyed by DestroySingleton. This method does nothing and will be removed.")]
    public void RegisterDisposableObject(string objectName, IDisposable instance)
    {
    }

    /// <summary>
    /// Determines whether the given object name is already in use within this factory,
    /// i.e. whether there is a local object or alias registered under this name or
    /// an inner object created with this name.
    /// </summary>
    /// <param name="objectName">Name of the object to check.</param>
    /// <returns>
    /// 	<c>true</c> if is object name in use; otherwise, <c>false</c>.
    /// </returns>
    public bool IsObjectNameInUse(string objectName)
    {
        return IsAlias(objectName) || ContainsLocalObject(objectName);
    }

    private SingletonSlot GetSingletonSlot(string name)
    {
        return singletonSlots.GetOrAdd(name, _ => new SingletonSlot());
    }

    /// <summary>
    /// What one thread is getting from definitions, over all factories, and the singletons that disposals have left to
    /// it. The thread gets in with <see cref="Enter"/>, once for each object inside another, and out by disposing what
    /// that returns. Once it is out of all of them, the singletons are destroyed, the last one first: what is made
    /// around one of them can need it until then.
    /// </summary>
    private protected sealed class ThreadCreations : IDisposable
    {
        [ThreadStatic] private static ThreadCreations t_current;

        private int _depth;

        // in the order in which they are destroyed from the end; null on a thread that has none
        private List<LeftSingleton> _left;

        public static ThreadCreations Enter()
        {
            ThreadCreations creations = t_current ??= new ThreadCreations();
            creations._depth++;
            return creations;
        }

        public void Dispose()
        {
            if (--_depth > 0 || _left == null)
            {
                return;
            }

            List<LeftSingleton> left = _left;
            _left = null;
            for (int i = left.Count - 1; i >= 0; i--)
            {
                LeftSingleton singleton = left[i];
                try
                {
                    singleton.Factory.DestroyLeftSingleton(singleton.Name, singleton.Instance, singleton.Definition);
                }
                catch (Exception ex)
                {
                    // this runs in a finally: the others are still destroyed, and what a creation threw reaches its caller
                    singleton.Factory.log.LogError(ex, "Destruction of object '{ObjectName}' failed", singleton.Name);
                }
            }
        }

        /// <summary>
        /// Whether a singleton of the factory has been left to the thread.
        /// </summary>
        public bool HasSingletonOf(AbstractObjectFactory factory) => _left != null && IndexOf(factory, null) >= 0;

        public LeftSingleton Find(AbstractObjectFactory factory, string name)
        {
            int index = _left == null ? -1 : IndexOf(factory, name);
            return index < 0 ? null : _left[index];
        }

        public LeftSingleton Take(AbstractObjectFactory factory, string name)
        {
            LeftSingleton singleton = Find(factory, name);
            if (singleton != null)
            {
                _left.Remove(singleton);
            }

            return singleton;
        }

        public void Add(List<LeftSingleton> inOrderOfDestruction)
        {
            inOrderOfDestruction.Reverse();
            (_left ??= new List<LeftSingleton>()).AddRange(inOrderOfDestruction);
        }

        // a null name stands for any
        private int IndexOf(AbstractObjectFactory factory, string name)
        {
            StringComparison comparison = factory.IsCaseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            for (int i = 0; i < _left.Count; i++)
            {
                if (ReferenceEquals(_left[i].Factory, factory) && (name == null || string.Equals(_left[i].Name, name, comparison)))
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>
        /// A singleton that a thread has to destroy, with the definition it was made from.
        /// </summary>
        public sealed class LeftSingleton
        {
            public LeftSingleton(AbstractObjectFactory factory, string name, object instance, RootObjectDefinition definition)
            {
                Factory = factory;
                Name = name;
                Instance = instance;
                Definition = definition;
            }

            public AbstractObjectFactory Factory { get; }

            public string Name { get; }

            public object Instance { get; }

            public RootObjectDefinition Definition { get; }

            // what a singleton factory object has made, which the cache does not keep for it any more
            public object Product { get; set; }
        }
    }

    /// <summary>
    /// The place of one singleton. A thread keeps the lock on it while it creates the object.
    /// </summary>
    /// <remarks>
    /// It is written under the lock on <see cref="singletonCache"/>, so that both always have the same object.
    /// </remarks>
    [Serializable]
    private sealed class SingletonSlot
    {
        private volatile object _current;
        private volatile object _finished;

        private volatile int _replaced;

        /// <summary>
        /// The id of the thread that is creating the object, or 0. Changed in the lock on <see cref="singletonCache"/>,
        /// by the thread that has the lock of this slot.
        /// </summary>
        public int Creator { get; set; }

        /// <summary>
        /// Whether the creator has to destroy the object when it is made. Used in the lock on
        /// <see cref="singletonCache"/>.
        /// </summary>
        public bool DestroyWhenCreated { get; set; }

        /// <summary>
        /// Whether the object that is being created must not stay in the cache. Used in the lock on
        /// <see cref="singletonCache"/>.
        /// </summary>
        public bool NotToBeKept { get; set; }

        /// <summary>
        /// <see cref="Replaced"/> at the start of the last creation that used the definition the name had then, or 0.
        /// Used in the lock on <see cref="singletonCache"/>.
        /// </summary>
        public int MadeFrom { get; set; }

        /// <summary>
        /// Forgets the creator, and what was asked of it. Called in the lock on <see cref="singletonCache"/>.
        /// </summary>
        public void EndCreation()
        {
            Creator = 0;
            DestroyWhenCreated = false;
            NotToBeKept = false;
        }

        /// <summary>
        /// How often the definition of the name has been replaced. Changed in the lock on <see cref="singletonCache"/>.
        /// </summary>
        public int Replaced
        {
            get => _replaced;
            set => _replaced = value;
        }

        /// <summary>
        /// The object in the cache. It gets there before it is finished, so that objects can refer to each other, and
        /// only the thread that has the lock of this slot may see it then.
        /// </summary>
        public object Current => _current;

        /// <summary>
        /// The same object once every thread may see it, and <c>null</c> before.
        /// </summary>
        public object Finished => _finished;

        public void Set(object instance)
        {
            _finished = null;
            _current = instance;
        }

        public void Finish() => _finished = _current;
    }

    [Serializable]
    private class LogicalThreadContextSetVariable : IDisposable
    {
        private readonly string name = Guid.NewGuid().ToString();

        public HashSet<string> Value
        {
            get
            {
                if (!(LogicalThreadContext.GetData(name) is HashSet<string> set))
                {
                    set = new HashSet<string>();
                    LogicalThreadContext.SetData(name, set);
                }

                return set;
            }
        }

        public void Dispose()
        {
            LogicalThreadContext.FreeNamedDataSlot(name);
        }
    }

    /// <summary>
    /// Makes a distinction between sort order and object identity.
    /// This is important when used with <see cref="ISet"/>, since most
    /// implementations assume Order == Identity
    /// </summary>
    [Serializable]
    private class ObjectOrderComparator : OrderComparator
    {
        public static readonly ObjectOrderComparator ObjectOrderComparatorInstance = new ObjectOrderComparator();

        /// <summary>
        /// Handle the case when both objects have equal sort order priority. By default returns 0,
        /// but may be overriden for handling special cases.
        /// </summary>
        /// <param name="o1">The first object to compare.</param>
        /// <param name="o2">The second object to compare.</param>
        /// <returns>
        /// -1 if first object is less then second, 1 if it is greater, or 0 if they are equal.
        /// </returns>
        protected override int CompareEqualOrder(object o1, object o2)
        {
            if (ReferenceEquals(o1, o2))
                return 0;
            if (o1 == null)
                return 1;
            if (o2 == null)
                return -1;
            return o1.GetHashCode().CompareTo(o2.GetHashCode());
        }
    }
}
