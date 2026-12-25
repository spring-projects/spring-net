---
title: "Common Logging"
description: "How Spring.NET writes its log through the Common.Logging library."
---

<div id="logging"></div>

## Introduction {#logging-abstract}

Spring uses a simple logging abstraction in order to provide a layer of indirection between logging calls made by Spring and the specific logging library used in your application (log4net, EntLib logging, NLog). The library is available for .NET 1.0, 1.1, and 2.0 with both debug and strongly signed assemblies. Since this need is not specific to Spring, the logging library was moved out of the Spring project and into a more general open source project called [Common Infrastructure Libraries for .NET](http://netcommon.sourceforge.net/). The logging abstraction within the project is known as Common.Logging. Note that it is not the intention of this library to be a replacement for the many fine logging libraries that are out there. The API is incredibly minimal and will very likely stay that way. Please note that this library is intended only for use where the paramount requirement is portability and you will generally be better served by using a specific logging implementation so that you can leverage its advanced features and extended APIs to your advantage.

You can find online documentation on how to configure Common.Logging is available in [HTML](http://netcommon.sourceforge.net/doc-latest/reference/html/index.html) , [PDF](http://netcommon.sourceforge.net/doc-latest/reference/pdf/commong-logging-reference.pdf), and [HTML Help](http://netcommon.sourceforge.net/doc-latest/reference/htmlhelp/htmlhelp.chm) formats.
