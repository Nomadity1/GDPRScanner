using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Scanning.Consent;

/// <summary>
/// Prepares a rejection only for a recognized Cookiebot dialog with three known optional categories.
/// Reads checkbox state before changing it, never changes necessary cookies, and refuses unknown controls.
/// A final verification is required immediately before the caller clicks Save selection or Reject.
/// This component prepares the choice; RejectPageScanner owns the click, measurement and error handling.
/// </summary>
internal static class CookiebotRejectSettings
{
    // The ID for Cookiebot's dialog root is always the same,
    // but the IDs for the category checkboxes are not guaranteed to be consistent across all implementations.
    private const string Root = "#CybotCookiebotDialog";
    private const string Prefix = "CybotCookiebotDialogBodyLevelButton";
    private static readonly string[] OptionalIds = [Prefix + "Preferences", Prefix + "Statistics", Prefix + "Marketing"];
    private const string NecessaryId = Prefix + "Necessary";
    private static readonly Regex SaveName = new(
        @"^\s*(avvisa( alla)?|neka( alla)?|reject( all)?|decline( all)?|tillåt urval|tillåt valda|allow selection|allow selected|save (selection|preferences)|spara (val|inställningar))\s*[.!]?\s*$",
        RegexOptions.IgnoreCase);

    internal sealed record Preparation(ILocator? Control, string? Error, bool Supported);

    internal static async Task<Preparation> PrepareAsync(IPage page, CancellationToken token)
    {
        var banner = page.Locator(Root);
        if (await banner.CountAsync().WaitAsync(token) != 1 || !await banner.IsVisibleAsync().WaitAsync(token))
            return new(null, "No direct Reject control or supported Cookiebot settings dialog was found.", false);

        foreach (var id in OptionalIds.Append(NecessaryId))
            if (await banner.Locator("#" + id).CountAsync().WaitAsync(token) != 1)
                return new(null, "The Cookiebot categories are incomplete. No selection was saved.", false);

        // Open only known Cookiebot settings controls, never arbitrary page buttons.
        if (!await CategoriesVisibleAsync(banner, token))
        {
            var openers = banner.Locator(
                "#CybotCookiebotDialogBodyLevelButtonCustomize, #CybotCookiebotDialogBodyButtonDetails");
            var visible = new List<ILocator>();
            for (var i = 0; i < await openers.CountAsync().WaitAsync(token); i++)
                if (await openers.Nth(i).IsVisibleAsync().WaitAsync(token)) visible.Add(openers.Nth(i));
            if (visible.Count != 1 || !await visible[0].IsEnabledAsync().WaitAsync(token))
                return new(null, "The Cookiebot categories could not be opened with a supported settings control.", false);
            await visible[0].ClickAsync(new() { Timeout = 5_000 }).WaitAsync(token);
            foreach (var id in OptionalIds)
                await banner.Locator("#" + id).WaitForAsync(new() { State = WaitForSelectorState.Visible, Timeout = 3_000 }).WaitAsync(token);
        }

        if (!await ValidStructureAsync(banner, token))
            return new(null, "The Cookiebot categories are incomplete or contain unsupported controls. No selection was saved.", false);

        foreach (var id in OptionalIds)
        {
            var category = banner.Locator("#" + id);
            if (await category.IsCheckedAsync().WaitAsync(token))
            {
                if (!await category.IsEnabledAsync().WaitAsync(token))
                    return new(null, "An enabled optional category could not be turned off. No selection was saved.", true);
                await category.SetCheckedAsync(false, new() { Timeout = 5_000 }).WaitAsync(token);
            }
        }

        if (!await VerifyAsync(page, token))
            return new(null, "The optional categories could not be verified as disabled. No selection was saved.", true);

        // The selection control may change its accessible name to Reject after all options are off.
        var buttons = banner.GetByRole(AriaRole.Button, new LocatorGetByRoleOptions { NameRegex = SaveName });
        var choices = new List<ILocator>();
        for (var i = 0; i < await buttons.CountAsync().WaitAsync(token); i++)
        {
            var button = buttons.Nth(i);
            if (await button.IsVisibleAsync().WaitAsync(token) && await button.IsEnabledAsync().WaitAsync(token))
                choices.Add(button);
        }
        return choices.Count == 1
            ? new(choices[0], null, true)
            : new(null, "A unique Reject or Save selection control could not be identified. No selection was saved.", true);
    }

    internal static async Task<bool> VerifyAsync(IPage page, CancellationToken token)
    {
        var banner = page.Locator(Root);
        if (await banner.CountAsync().WaitAsync(token) != 1 || !await banner.IsVisibleAsync().WaitAsync(token)
            || !await ValidStructureAsync(banner, token)) return false;
        foreach (var id in OptionalIds)
        {
            if (await banner.Locator("#" + id).IsCheckedAsync().WaitAsync(token)) return false;
            var mirror = banner.Locator("#" + id + "Inline");
            if (await mirror.CountAsync().WaitAsync(token) == 1 && await mirror.IsCheckedAsync().WaitAsync(token)) return false;
        }
        return true;
    }

    private static async Task<bool> CategoriesVisibleAsync(ILocator banner, CancellationToken token)
    {
        foreach (var id in OptionalIds)
        {
            var category = banner.Locator("#" + id);
            if (await category.CountAsync().WaitAsync(token) != 1 || !await category.IsVisibleAsync().WaitAsync(token)) return false;
        }
        return true;
    }

    private static async Task<bool> ValidStructureAsync(ILocator banner, CancellationToken token)
    {
        if (!await CategoriesVisibleAsync(banner, token)) return false;
        // Cookiebot renders hidden Inline mirrors in its details tab. Only known mirrors are allowed.
        // Unknown controls are rejected even when hidden; a separate hidden CCPA checkbox must be off.
        var structureIsKnown = await banner.EvaluateAsync<bool>("""
            banner => {
                const prefix = 'CybotCookiebotDialogBodyLevelButton';
                const categories = ['Necessary', 'Preferences', 'Statistics', 'Marketing'];
                const allowed = new Set(categories.flatMap(name => [prefix + name, prefix + name + 'Inline']));
                const controls = [...banner.querySelectorAll('input[type="checkbox"], [role="checkbox"], [role="switch"]')];
                const ids = controls.map(e => e.id);
                if (new Set(ids).size !== ids.length) return false;
                return controls.every(e => {
                    if (e.localName !== 'input' || e.type !== 'checkbox') return false;
                    if (e.id === 'CybotCookiebotDialogBodyContentCheckboxPersonalInformation')
                        return !e.checked && !e.checkVisibility();
                    if (!allowed.has(e.id)) return false;
                    if (e.id === prefix + 'NecessaryInline') return e.checked && e.disabled;
                    return true;
                });
            }
            """).WaitAsync(token);
        if (!structureIsKnown) return false;
        var necessary = banner.Locator("#" + NecessaryId);
        return await necessary.IsCheckedAsync().WaitAsync(token) && !await necessary.IsEnabledAsync().WaitAsync(token);
    }
}
