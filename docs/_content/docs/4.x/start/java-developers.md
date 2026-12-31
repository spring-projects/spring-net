---
title: Spring.NET for Java developers
description: What has another name, and what works differently, if you know the Spring Framework for Java.
---

The model is the one you know: a context, definitions, injection, proxies and templates. "Bean" is called "object", names follow .NET, and there is nothing like Spring Boot.

## Names

| Java | .NET |
|---|---|
| Bean | Object |
| `ApplicationContext` | `IApplicationContext` |
| `ClassPathXmlApplicationContext` | `XmlApplicationContext` |
| `AnnotationConfigApplicationContext` | `CodeConfigApplicationContext` |
| `@Configuration`, `@Bean` | `[Configuration]`, `[ObjectDef]` |
| `@Component`, `@Service`, `@Repository` | `[Component]`, `[Service]`, `[Repository]` |
| `@Autowired`, `@Qualifier`, `@Value` | `[Autowired]`, `[Qualifier]`, `[Value]` |
| `@PostConstruct`, `@PreDestroy` | `[PostConstruct]`, `[PreDestroy]` |
| `@Transactional` | `[Transaction]` |
| `FactoryBean`, `BeanPostProcessor` | `IFactoryObject`, `IObjectPostProcessor` |
| `JdbcTemplate` | `AdoTemplate` |
| `JmsTemplate` | `NmsTemplate` |
| `classpath:beans.xml` | `assembly://Shop/Shop/objects.xml` |

In XML, `<beans>` and `<bean class="…">` become `<objects>` and `<object type="Type, Assembly">`. There is no class path, so a type name includes its assembly.

## What works differently

- **No component model beyond the container.** There is no auto-configuration, no starter and no embedded server. The Generic Host and ASP.NET Core do that work in .NET.
- **`[ObjectDef]` methods are `virtual` and take no parameters.** In Java, a `@Bean` method can ask for its dependencies as parameters. Here they come from another method or from an `[Autowired]` property.
- **No `@Profile`, `@Conditional` or `@Scheduled`.** Use an `if` in the program that builds the context, and [Quartz.NET](../integration/scheduling.md) for jobs.
- **Transactions roll back for every exception.** .NET has no checked exceptions. `NoRollbackFor` names the ones to commit for.
- **Proxies are for interfaces, or for virtual methods.** A class that implements an interface is proxied through it.
- **Not every aspect works on async methods.** The cache and a retry wait for them, `[Transaction]` only with `TxScopeTransactionManager`. See [Spring aspects and async methods](../aspects/async.md).
- **No AspectJ expressions.** Pointcuts are objects that match by attribute, by regular expression or by type.

Start with the [quick start](quick-start.md).
