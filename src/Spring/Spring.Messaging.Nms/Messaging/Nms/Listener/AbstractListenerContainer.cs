/*
 * Copyright 2002-2010 the original author or authors.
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

using System.Runtime.Serialization;
using Apache.NMS;
using Microsoft.Extensions.Logging;
using Spring.Context;
using Spring.Messaging.Nms.Connections;
using Spring.Messaging.Nms.Support;
using Spring.Messaging.Nms.Support.Destinations;
using Spring.Objects.Factory;

namespace Spring.Messaging.Nms.Listener;

/// <summary>
/// Common base class for all containers which need to implement listening
/// based on a Connection (either shared or freshly obtained for each attempt).
/// Inherits basic Connection and Session configuration handling from the
/// <see cref="NmsAccessor"/> base class.
/// </summary>
/// <remarks>
/// <para>
/// This class provides basic lifecycle management, in particular management
/// of a shared Connection. Subclasses are supposed to plug into this
/// lifecycle, implementing the <see cref="SharedConnectionEnabled"/> as well as
/// </para>
/// </remarks>
/// <author>Juergen Hoeller</author>
/// <author>Mark Pollack(.NET)</author>
public abstract class AbstractListenerContainer : NmsDestinationAccessor, ILifecycle, IObjectNameAware, IDisposable
{
    private readonly ILogger<AbstractListenerContainer> logger = LogManager.GetLogger<AbstractListenerContainer>();

    private String clientId;

    private bool autoStartup = true;

    private string objectName;

    private IConnection sharedConnection;

    private bool sharedConnectionStarted = false;

    // How often the factory of the shared connection had been disposed when that connection was asked for.
    private volatile int factoryDisposals;

    // A connection that failed to start and that its factory can't replace. Guarded by sharedConnectionMonitor.
    private IConnection unstartable;

    /// <summary>
    /// The monitor object to lock on when performing operations on the connection.
    /// </summary>
    protected object sharedConnectionMonitor = new object();

    private volatile bool active = false;

    private bool running = false;

    private volatile bool shutDown;

    // The number of Shutdown() calls that have not returned. Guarded by lifecycleMonitor.
    private int shutdownsUnderWay;

    /// <summary>
    /// The monitor object to lock on when performing operations that update the lifecycle of the container.
    /// </summary>
    protected object lifecycleMonitor = new object();

    /// <summary>
    /// Gets or sets the client id for a shared Connection created and used by this container.
    /// </summary>
    /// <remarks>
    /// Note that client ids need to be unique among all active Connections
    /// of the underlying JMS provider. Furthermore, a client id can only be
    /// assigned if the original ConnectionFactory hasn't already assigned one.
    /// </remarks>
    /// <value>The client id.</value>
    public string ClientId
    {
        set { clientId = value; }
        get { return clientId; }
    }

    /// <summary> Set whether to automatically start the listener after initialization.
    /// <p>Default is "true"; set this to "false" to allow for manual startup.</p>
    /// </summary>
    public virtual bool AutoStartup
    {
        set { this.autoStartup = value; }
    }

    /// <summary>
    /// Set the name of the object in the object factory that created this object.
    /// </summary>
    /// <value>The name of the object in the factory.</value>
    /// <remarks>
    /// 	<p>
    /// Invoked after population of normal object properties but before an init
    /// callback like <see cref="Spring.Objects.Factory.IInitializingObject"/>'s
    /// <see cref="Spring.Objects.Factory.IInitializingObject.AfterPropertiesSet"/>
    /// method or a custom init-method.
    /// </p>
    /// </remarks>
    public string ObjectName
    {
        set { objectName = value; }
    }

    /// <summary>
    /// Gets a value indicating whether this container is currently running,
    /// that is, whether it has been started and not stopped yet.
    /// </summary>
    /// <value>
    /// 	<c>true</c> if this container is running; otherwise, <c>false</c>.
    /// </value>
    public bool IsRunning
    {
        get
        {
            lock (lifecycleMonitor)
            {
                return (running && RunningAllowed);
            }
        }
    }

    /// <summary>
    /// Notes that this container has been stopped, without doing anything about the shared connection.
    /// </summary>
    private protected void MarkStopped()
    {
        lock (lifecycleMonitor)
        {
            running = false;
            System.Threading.Monitor.PulseAll(lifecycleMonitor);
        }
    }

    /// <summary>
    /// Notes that this container has been started, without doing anything about the shared connection.
    /// </summary>
    private protected void MarkStarted()
    {
        lock (lifecycleMonitor)
        {
            running = true;
            System.Threading.Monitor.PulseAll(lifecycleMonitor);
        }
    }

    /// <summary>
    /// Gets a value indicating whether <see cref="Shutdown"/> has been called, which it may still be busy with, and
    /// <see cref="TryTakeBackShutdown"/> has not succeeded since.
    /// </summary>
    private protected bool IsShutDown => shutDown;

    /// <summary>
    /// Notes that this container is to be started again after a <see cref="Shutdown"/> that has returned.
    /// </summary>
    /// <returns><c>false</c> if a <see cref="Shutdown"/> is still under way.</returns>
    private protected bool TryTakeBackShutdown()
    {
        lock (lifecycleMonitor)
        {
            if (shutdownsUnderWay > 0)
            {
                return false;
            }

            if (shutDown)
            {
                shutDown = false;
                active = true;
            }

            return true;
        }
    }

    /// <summary>
    /// Gets a value indicating whether this container has been started and not stopped yet, whatever
    /// <see cref="RunningAllowed"/> says.
    /// </summary>
    private protected bool IsStarted
    {
        get
        {
            lock (lifecycleMonitor)
            {
                return running;
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether the shared connection delivers messages. After <see cref="StopSharedConnection"/>
    /// it still does if others share it, because they need it running.
    /// </summary>
    private protected bool IsSharedConnectionStarted
    {
        get
        {
            lock (sharedConnectionMonitor)
            {
                return sharedConnection != null && sharedConnection.IsStarted;
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether this container's listeners are generally allowed to run.
    /// </summary>
    /// <remarks>
    /// <para>
    /// >This implementation always returns <code>true</code>; the default 'running'
    /// state is purely determined by <see cref="Start"/>/<see cref="Stop"/>.
    /// </para>
    /// <para>
    /// Subclasses may override this method to check against temporary
    /// conditions that prevent listeners from actually running. In other words,
    /// they may apply further restrictions to the 'running' state, returning
    /// <code>false</code> if such a restriction prevents listeners from running.
    /// </para>
    /// </remarks>
    /// <value><c>true</c> if running allowed; otherwise, <c>false</c>.</value>
    protected virtual bool RunningAllowed
    {
        get
        {
            return true;
        }
    }

    /// <summary>
    /// Gets a value indicating whether	this container is currently active,
    /// that is, whether it has been set up but not shut down yet.
    /// </summary>
    /// <value><c>true</c> if active; otherwise, <c>false</c>.</value>
    public virtual bool Active
    {
        get
        {
            lock (this.lifecycleMonitor)
            {
                return this.active;
            }
        }
    }

    /// <summary> Return whether a shared NMS Connection should be maintained
    /// by this listener container base class.
    /// </summary>
    /// <seealso cref="SharedConnection"/>
    protected abstract bool SharedConnectionEnabled { get; }

    /// <summary>
    /// Gets the shared connection maintained by this container.
    /// Available after initialization.
    /// </summary>
    /// <value>The shared connection (never null)</value>
    /// <exception cref="InvalidOperationException">if this container does not maintain a
    /// shared Connection, or if the Connection hasn't been initialized yet.
    /// </exception>
    /// <see cref="SharedConnectionEnabled"/>
    protected IConnection SharedConnection
    {
        get
        {
            if (!SharedConnectionEnabled)
            {
                throw new InvalidOperationException("This listener container does not maintain a shared IConnection");
            }

            lock (this.sharedConnectionMonitor)
            {
                if (this.sharedConnection == null)
                {
                    throw new SharedConnectionNotInitializedException("This listener container's shared Connection has not been initialized yet");
                }

                return this.sharedConnection;
            }
        }
    }

    /// <summary>
    /// Call base class method, then <see cref="ValidateConfiguration"/> and then <see cref="Initialize"/>
    /// </summary>
    public override void AfterPropertiesSet()
    {
        base.AfterPropertiesSet();
        ValidateConfiguration();
        Initialize();
    }

    /// <summary>
    /// Validates the configuration of this container.  The default implementation
    /// is empty.  To be overriden in subclasses.
    /// </summary>
    protected virtual void ValidateConfiguration()
    {
    }

    /// <summary>
    /// Calls <see cref="Shutdown"/> when the application context destroys the container instance.
    /// </summary>
    public void Dispose()
    {
        Shutdown();
    }

    /// <summary>
    /// Initializes this container.  Creates a Connection, starts the Connection
    /// (if the property <see cref="AutoStartup"/> hasn't been turned off), and calls
    /// <see cref="DoInitialize"/>.
    /// </summary>
    /// <remarks>A container whose startup fails is shut down.</remarks>
    /// <exception cref="NMSException">If startup failed</exception>
    public virtual void Initialize()
    {
        try
        {
            lock (this.lifecycleMonitor)
            {
                this.active = true;
                this.shutDown = false;
                System.Threading.Monitor.PulseAll(this.lifecycleMonitor);
            }

            if (this.autoStartup)
            {
                DoStart();
            }

            DoInitialize();
        }
        catch (Exception)
        {
            // Nothing may go on: a recovery that the failure has set off would connect the container later, and it
            // would receive.
            try
            {
                Shutdown();
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not shut down the listener container that failed to start");
            }

            throw;
        }
    }

    /// <summary>
    /// Stop the shared connection, call <see cref="DoShutdown"/>, and close this container.
    /// </summary>
    public virtual void Shutdown()
    {
        logger.LogDebug("Shutting down message listener container");
        bool wasRunning = false;
        lock (this.lifecycleMonitor)
        {
            wasRunning = this.running;
            this.running = false;
            this.active = false;
            this.shutDown = true;
            shutdownsUnderWay++;
            System.Threading.Monitor.PulseAll(this.lifecycleMonitor);
        }

        try
        {
            if (wasRunning && SharedConnectionEnabled)
            {
                try
                {
                    StopSharedConnectionOnShutdown();
                }
                catch (Exception ex)
                {
                    logger.LogDebug(ex, "Could not stop NMS Connection on shutdown");
                }
            }

            // Shut down the invokers
            try
            {
                DoShutdown();
            }
            finally
            {
                ReleaseSharedConnection();
            }
        }
        finally
        {
            lock (this.lifecycleMonitor)
            {
                shutdownsUnderWay--;
            }
        }
    }

    /// <summary>
    /// Stops the shared connection at the start of <see cref="Shutdown"/>.
    /// </summary>
    private protected virtual void StopSharedConnectionOnShutdown()
    {
        StopSharedConnection();
    }

    /// <summary>
    /// Releases the shared connection at the end of <see cref="Shutdown"/>.
    /// </summary>
    private protected virtual void ReleaseSharedConnection()
    {
        lock (sharedConnectionMonitor)
        {
            ConnectionFactoryUtils.ReleaseConnection(sharedConnection, ConnectionFactory, false);
        }
    }

    /// <summary>
    /// Releases the shared connection, so that the next <see cref="EstablishSharedConnection"/> creates a new one.
    /// </summary>
    private protected void DiscardSharedConnection()
    {
        lock (sharedConnectionMonitor)
        {
            ConnectionFactoryUtils.ReleaseConnection(sharedConnection, ConnectionFactory, sharedConnectionStarted);
            sharedConnection = null;
        }
    }

    /// <summary>
    /// Starts this container.
    /// </summary>
    /// <exception cref="NMSException">if starting failed.</exception>
    public void Start()
    {
        DoStart();
    }

    /// <summary>
    /// Start the shared Connection, if any, and notify all invoker tasks.
    /// </summary>
    protected virtual void DoStart()
    {
        // Lazily establish a shared Connection, if necessary.
        if (SharedConnectionEnabled)
        {
            EstablishSharedConnection();
        }

        MarkStarted();

        // Start the shared Connection, if any.
        if (SharedConnectionEnabled)
        {
            StartSharedConnection();
        }
    }

    /// <summary>
    /// Stops this container.
    /// </summary>
    /// <exception cref="NMSException">if stopping failed.</exception>
    public void Stop()
    {
        DoStop();
    }

    /// <summary>
    /// Notify all invoker tasks and stop the shared Connection, if any.
    /// </summary>
    /// <exception cref="NMSException">if thrown by NMS API methods.</exception>
    /// <see cref="StopSharedConnection"/>
    protected virtual void DoStop()
    {
        MarkStopped();

        if (SharedConnectionEnabled)
        {
            StopSharedConnection();
        }
    }

    /// <summary>
    /// Register any invokers within this container.
    /// Subclasses need to implement this method for their specific
    /// invoker management process.  A shared Connection, if any, will already have been
    /// started at this point.
    /// </summary>
    protected abstract void DoInitialize();

    /// <summary>
    /// Close the registered invokers.  Subclasses need to implement this method
    /// for their specific invoker management process. A shared Connection, if any,
    /// will automatically be closed afterwards.
    /// </summary>
    protected abstract void DoShutdown();

    /// <summary>
    /// Establishes a shared Connection for this container.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The default implementation delegates to <see cref="CreateSharedConnection"/>
    /// which does one immediate attempt and throws an exception if it fails.
    /// Can be overridden to have a recovery process in place, retrying
    /// until a Connection can be successfully established.
    /// </para>
    /// </remarks>
    /// <exception cref="NMSException">If thrown by NMS API methods</exception>
    protected virtual void EstablishSharedConnection()
    {
        lock (sharedConnectionMonitor)
        {
            if (sharedConnection == null)
            {
                sharedConnection = ConnectSharedConnection();
                logger.LogDebug("Established shared NMS Connection");
            }
        }
    }

    /// <summary>
    /// Refreshes the shared connection that this container holds.
    /// </summary>
    /// <remarks>
    /// Called on startup and also after an infrastructure exception
    /// that occurred during invoker setup and/or execution.
    /// </remarks>
    /// <exception cref="NMSException">If thrown by NMS API methods</exception>
    protected void RefreshSharedConnection()
    {
        lock (sharedConnectionMonitor)
        {
            ConnectionFactoryUtils.ReleaseConnection(sharedConnection, ConnectionFactory, sharedConnectionStarted);
            sharedConnection = ConnectSharedConnection();
            if (sharedConnectionStarted)
            {
                StartConnection();
            }
        }
    }

    // Noted before connecting, so that a Dispose() that comes meanwhile counts. Not in CreateSharedConnection(), which
    // an override can replace without calling it.
    private IConnection ConnectSharedConnection()
    {
        factoryDisposals = FactoryDisposals;
        return CreateSharedConnection();
    }

    private int FactoryDisposals => (ConnectionFactory as SingleConnectionFactory)?.Disposals ?? 0;

    // Whether the factory has been disposed since the shared connection was asked for. A SingleConnectionFactory
    // connects again for whoever asks it afterwards.
    private protected bool FactoryDisposed => FactoryDisposals != factoryDisposals;

    /// <summary>
    /// Creates the shared connection for this container.
    /// </summary>
    /// <remarks>
    /// The default implementation creates a standard Connection
    /// and prepares it through <see cref="PrepareSharedConnection"/>
    /// </remarks>
    /// <returns>the prepared Connection</returns>
    /// <exception cref="NMSException">if the creation failed.</exception>
    protected virtual IConnection CreateSharedConnection()
    {
        IConnection con = CreateConnection();
        try
        {
            PrepareSharedConnection(con);
            return con;
        }
        catch (Exception)
        {
            NmsUtils.CloseConnection(con);
            throw;
        }
    }

    /// <summary>
    /// Prepares the given connection, which is about to be registered
    /// as shared Connection for this container.
    /// </summary>
    /// <remarks>
    /// The default implementation sets the specified client id, if any.
    /// Subclasses can override this to apply further settings.
    /// </remarks>
    /// <param name="connection">The connection to prepare.</param>
    /// <exception cref="NMSException">If the preparation efforts failed.</exception>
    protected virtual void PrepareSharedConnection(IConnection connection)
    {
        if (ClientId != null)
        {
            connection.ClientId = ClientId;
        }
    }

    /// <summary>
    /// Starts the shared connection.
    /// </summary>
    /// <remarks>
    /// A connection that fails to start, and does not report that it is started, is not used any more: the next
    /// <see cref="EstablishSharedConnection"/> creates a new one. A connection that was given to a
    /// <see cref="SingleConnectionFactory"/> can't be replaced. It is not started again, except after an
    /// <see cref="InvalidClientIDException"/>, or once it reports that it is started.
    /// </remarks>
    /// <exception cref="NMSException">If the connection could not be started</exception>
    /// <see cref="Start"/>
    protected virtual void StartSharedConnection()
    {
        lock (sharedConnectionMonitor)
        {
            if (sharedConnection != null)
            {
                sharedConnectionStarted = true;
                StartConnection();
            }
        }
    }

    // Call with sharedConnectionMonitor held.
    private void StartConnection()
    {
        IConnection starting = sharedConnection;
        if (ReferenceEquals(starting, unstartable) && !starting.IsStarted)
        {
            sharedConnection = null;
            throw new NMSException("The shared Connection has failed to start before, and its ConnectionFactory has no other one");
        }

        try
        {
            starting.Start();
        }
        catch (Exception ex)
        {
            if (!starting.IsStarted)
            {
                DiscardUnstartedConnection(ex);
                throw;
            }

            logger.LogWarning(ex, "Ignoring Connection start exception - the Connection is started");
        }

        // It works after all, so it can be started again when its owner has stopped it.
        unstartable = null;
    }

    // ActiveMQ can't use a connection any more whose Start() has failed: it loops for ever when asked for a session.
    // Only one whose client id the broker has refused it can try again.
    private void DiscardUnstartedConnection(Exception failure)
    {
        IConnection failed = sharedConnection;
        sharedConnection = null;

        // Closing a shared connection does nothing, so its factory has to replace it.
        SingleConnectionFactory factory = (failed as CloseSupressingConnection)?.Factory ?? ConnectionFactory as SingleConnectionFactory;
        if (factory == null)
        {
            NmsUtils.CloseConnection(failed);
        }
        else if (!factory.ResetUnstartedConnection(failed) && failure is not InvalidClientIDException)
        {
            unstartable = failed;
        }
    }

    /// <summary>
    /// Stops the shared connection.
    /// </summary>
    /// <exception cref="NMSException">if thrown by NMS API methods.</exception>
    protected virtual void StopSharedConnection()
    {
        lock (this.sharedConnectionMonitor)
        {
            if (this.sharedConnection != null)
            {
                try
                {
                    this.sharedConnectionStarted = false;
                    this.sharedConnection.Stop();
                }
                catch (System.InvalidOperationException ex)
                {
                    logger.LogWarning(ex, "Ignoring Connection stop exception - assuming already stopped");
                }
            }
        }
    }
}

/// <summary>
/// Exception that indicates that the initial setup of this container's
/// shared Connection failed. This is indicating to invokers that they need
/// to establish the shared Connection themselves on first access.
/// </summary>
[Serializable]
public class SharedConnectionNotInitializedException : NMSException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SharedConnectionNotInitializedException"/> class.
    /// </summary>
    public SharedConnectionNotInitializedException()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SharedConnectionNotInitializedException"/> class.
    /// </summary>
    /// <param name="message">The message.</param>
    public SharedConnectionNotInitializedException(string message) : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SharedConnectionNotInitializedException"/> class, with the specified message
    /// and root cause exception
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The inner exception.</param>
    public SharedConnectionNotInitializedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SharedConnectionNotInitializedException"/> class.
    /// </summary>
    /// <param name="info">The SerializationInfo that holds the serialized object data about the exception being thrown.</param>
    /// <param name="context">The StreamingContext that contains contextual information about the source or destination.</param>
#if NET
    [Obsolete(Obsoletions.LegacyFormatterImplMessage, DiagnosticId = Obsoletions.LegacyFormatterImplDiagId, UrlFormat = Obsoletions.SharedUrlFormat)]
#endif
    protected SharedConnectionNotInitializedException(SerializationInfo info, StreamingContext context) : base(info, context)
    {
    }
}
