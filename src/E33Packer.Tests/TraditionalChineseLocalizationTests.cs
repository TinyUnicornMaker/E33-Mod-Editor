using E33ModEditor.Core.Localization;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace E33Packer.Tests;

[TestClass]
public sealed class TraditionalChineseLocalizationTests
{
    [TestMethod]
    public void Supported_IncludesTraditionalChinese_CultureZhHant()
    {
        var language = ModLocalization.Find("zh-Hant");
        Assert.IsNotNull(language);
        Assert.AreEqual("zh-Hant", language.Code);
        Assert.AreEqual("zh-Hant", language.Culture);
        Assert.AreEqual("繁體中文", language.DisplayName);
    }

    [TestMethod]
    public void Catalog_CoversEveryEnglishEntryWithoutBlanks()
    {
        var en = ModLocalization.TableValues("en");
        var tr = ModLocalization.TableValues("zh-Hant");
        Assert.AreEqual(en.Count, tr.Count);
        foreach (var key in en.Keys)
        {
            Assert.IsTrue(tr.TryGetValue(key, out var value), $"missing zh-Hant key: {key.Replace('\0', '/')}");
            Assert.IsFalse(string.IsNullOrWhiteSpace(value), $"blank zh-Hant value: {key.Replace('\0', '/')}");
        }
    }

    [TestMethod]
    public void Validate_TraditionalChinese_IsStructurallyClean()
    {
        ModLocalization.ResetCache();
        ModLocalization.SetLanguage("zh-Hant");
        try
        {
            var issues = LocalizationKit.Validate("zh-Hant");
            Assert.AreEqual(0, issues.Count, string.Join("\n", issues));
        }
        finally
        {
            ModLocalization.ResetCache();
            ModLocalization.SetLanguage("en");
        }
    }
}
