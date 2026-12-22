using IBM.XMS;

namespace TestMqFileWatcher;

public sealed class QueueSender : IDisposable
{
    private readonly QueueManagerOptions _options;
    private readonly string _queueName;
    private IConnection? _conn;
    private ISession? _session;
    private IMessageProducer? _producer;

    public QueueSender(QueueManagerOptions options, string queueName)
    {
        _options = options;
        _queueName = queueName;
    }

    public void Send(string text)
    {
        try
        {
            EnsureConnected();
            _producer!.Send(_session!.CreateTextMessage(text));
        }
        catch
        {
            Reset();
            throw;
        }
    }

    private void EnsureConnected()
    {
        if (_producer != null) return;

        var cf = XMSFactoryFactory.GetInstance(XMSC.CT_WMQ).CreateConnectionFactory();
        cf.SetStringProperty(XMSC.WMQ_HOST_NAME, _options.HostName);
        cf.SetIntProperty(XMSC.WMQ_PORT, _options.Port);
        cf.SetStringProperty(XMSC.WMQ_CHANNEL, _options.Channel);
        cf.SetIntProperty(XMSC.WMQ_CONNECTION_MODE, XMSC.WMQ_CM_CLIENT);
        cf.SetStringProperty(XMSC.WMQ_QUEUE_MANAGER,         _options.QueueManagerName);
                if (!string.IsNullOrEmpty(_options.UserName))
        {
                    cf.SetStringProperty(XMSC.USERID, _options.UserName);
            cf.SetStringProperty(XMSC.PASSWORD, _options.Password ?? "");
        }

        _conn = cf.CreateConnection();
        _session = _conn.CreateSession(false, AcknowledgeMode.AutoAcknowledge);
        _producer = _session.CreateProducer(_session.CreateQueue(_queueName));
        _conn.Start();
    }

    private void Reset()
    {
        try
        {
            _producer?.Close();
            _session?.Close();
            _conn?.Close();
        }
        catch
        {
            // Preserve the original send exception if closing the connection fails.
        }

        _producer = null;
        _session = null;
        _conn = null;
    }

    public void Dispose() => Reset();
}
