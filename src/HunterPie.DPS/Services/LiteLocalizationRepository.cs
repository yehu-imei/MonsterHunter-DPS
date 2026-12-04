using HunterPie.Core.Client;
using HunterPie.Core.Client.Localization;
using HunterPie.Core.Client.Localization.Entity;
using System.IO;
using System.Reflection;
using System.Xml;

namespace HunterPie.DPS.Services;

/// <summary>
/// Lightweight XML localization lookup used by HunterPie game datasources.
/// </summary>
internal sealed class LiteLocalizationRepository : ILocalizationRepository
{
    private readonly Lazy<XmlDocument> _document = new(LoadDocument, LazyThreadSafetyMode.ExecutionAndPublication);

    public LocalizationData FindBy(string path)
    {
        XmlAttributeCollection? attrs = _document.Value.SelectSingleNode(path)?.Attributes;
        if (attrs?["String"]?.Value is not { } str)
            return DefaultData(path);

        return new LocalizationData(
            String: str,
            Description: attrs["Description"]?.Value ?? path,
            Affixation: Enum.TryParse(attrs["Affixation"]?.Value, out Affixation afx) ? afx : Affixation.Prefix,
            Order: short.TryParse(attrs["Order"]?.Value, out short ord) ? ord : (short)0
        );
    }

    public bool ExistsBy(string path) =>
        _document.Value.SelectSingleNode(path)?.Attributes?["String"]?.Value is not null;

    public string FindStringBy(string path) =>
        _document.Value.SelectSingleNode(path)?.Attributes?["String"]?.Value ?? path;

    public LocalizationData FindByEnum<T>(T value) where T : notnull
    {
        string name = value.ToString() ?? string.Empty;
        MemberInfo? member = value.GetType().GetMember(name).FirstOrDefault();
        LocalizationAttribute? attr = member?.GetCustomAttribute<LocalizationAttribute>();
        return attr is not null ? FindBy(attr.XPath) : DefaultData(name);
    }

    public IScopedLocalizationRepository WithScope(string scope) =>
        new LiteScopedLocalizationRepository(scope, this);

    private sealed class LiteScopedLocalizationRepository(
        string scope,
        LiteLocalizationRepository inner) : IScopedLocalizationRepository
    {
        public LocalizationData? TryFindBy(string id)
        {
            string fullPath = $"{scope}[@Id='{id}']";
            return inner.ExistsBy(fullPath) ? inner.FindBy(fullPath) : null;
        }

        public LocalizationData FindBy(string id) => inner.FindBy($"{scope}[@Id='{id}']");

        public string FindStringBy(string id) => inner.FindStringBy($"{scope}[@Id='{id}']");
    }

    private static LocalizationData DefaultData(string path) =>
        new(path, path, Affixation.Prefix, 0);

    private static XmlDocument LoadDocument()
    {
        var doc = new XmlDocument();
        string zhPath = Path.Combine(ClientInfo.LanguagesPath, "zh-cn.xml");
        string enPath = Path.Combine(ClientInfo.LanguagesPath, "en-us.xml");

        if (File.Exists(zhPath))
        {
            doc.Load(zhPath);
            return doc;
        }

        if (File.Exists(enPath))
        {
            doc.Load(enPath);
            return doc;
        }

        doc.LoadXml("<Strings />");
        return doc;
    }
}
