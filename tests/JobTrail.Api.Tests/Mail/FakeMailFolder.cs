using System.Reflection;
using MailKit;
using MailKit.Net.Imap;

namespace JobTrail.Api.Tests.Mail;

/// <summary>
/// An in-memory IMAP folder for the folder setup: name, subfolders, create and subscribe. Every other member throws.
/// </summary>
public class FakeMailFolder : DispatchProxy
{
    public string Name { get; private set; } = string.Empty;

    public bool Subscribed { get; set; }

    public bool RefuseSubscribe { get; set; }

    public List<FakeMailFolder> Children { get; } = [];

    public IMailFolder Folder { get; private set; } = null!;

    public static FakeMailFolder Create(string name, bool subscribed = false)
    {
        var folder = DispatchProxy.Create<IMailFolder, FakeMailFolder>();
        var fake = (FakeMailFolder)(object)folder;
        fake.Name = name;
        fake.Subscribed = subscribed;
        fake.Folder = folder;
        return fake;
    }

    public FakeMailFolder Add(string name, bool subscribed = false)
    {
        var child = Create(name, subscribed);
        child.RefuseSubscribe = RefuseSubscribe;
        Children.Add(child);
        return child;
    }

    public FakeMailFolder Child(string name) => Children.Single(c => c.Name == name);

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        var parameters = targetMethod?.GetParameters() ?? [];
        switch (targetMethod?.Name)
        {
            case "get_Name":
                return Name;
            case "get_IsSubscribed":
                return Subscribed;
            case "SubscribeAsync":
                if (RefuseSubscribe)
                {
                    return Task.FromException(new ImapCommandException(ImapCommandResponse.No, "Subscribe not allowed"));
                }

                Subscribed = true;
                return Task.CompletedTask;
            case "GetSubfoldersAsync" when parameters.Length == 2 && parameters[0].ParameterType == typeof(bool):
                return Task.FromResult<IList<IMailFolder>>(Children.Select(c => c.Folder).ToList());
            case "CreateAsync" when parameters.Length == 3 && parameters[1].ParameterType == typeof(bool):
                return Task.FromResult(Add((string)args![0]!).Folder);
            default:
                throw new NotSupportedException($"{targetMethod?.Name} is not faked.");
        }
    }
}
