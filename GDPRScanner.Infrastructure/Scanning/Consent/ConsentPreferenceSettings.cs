using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Scanning.Consent;

internal sealed record RejectSettingsPreparation(ILocator? Control, string? Error, bool Supported);

// Work only within the banner found by ConsentScanner, and require known categories before saving.
internal sealed class ConsentPreferenceSettings(ILocator banner)
{
    private const string CategoryControls =
        "input[type='checkbox'], input[type='radio'], [role='checkbox'], [role='switch'], [role='radio']";

    internal async Task<RejectSettingsPreparation> PrepareAsync(CancellationToken token)
    {
        var open = Buttons(ConsentActionLabels.OpenSettings);
        if (!await IsUsableAsync(open, token))
            return new(null, "A unique cookie preferences button could not be identified.", false);

        await open.ClickAsync(new() { Timeout = 5_000 }).WaitAsync(token);
        var save = Buttons(ConsentActionLabels.SaveSelection);
        try
        {
            await save.First.WaitForAsync(new() { State = WaitForSelectorState.Visible, Timeout = 3_000 }).WaitAsync(token);
        }
        catch (TimeoutException) when (!token.IsCancellationRequested)
        {
            return new(null, "No supported save control appeared in the cookie settings.", false);
        }
        var categories = await ReadCategoriesAsync(token);
        if (categories.Length == 0 || !await IsUsableAsync(save, token))
            return new(null, "The cookie preferences contain unrecognized categories or controls. No selection was saved.", false);

        var controls = banner.Locator(CategoryControls);
        for (var index = 0; index < categories.Length; index++)
        {
            if (categories[index] == "necessary") continue;

            var control = controls.Nth(index);
            if (await control.IsCheckedAsync().WaitAsync(token))
                await control.SetCheckedAsync(false, new() { Timeout = 5_000 }).WaitAsync(token);
        }

        return await VerifyAsync(token)
            ? new(save, null, true)
            : new(null, "The optional categories could not be verified as disabled. No selection was saved.", true);
    }

    internal async Task<bool> VerifyAsync(CancellationToken token)
    {
        if (!await IsUsableAsync(Buttons(ConsentActionLabels.SaveSelection), token)) return false;
        var categories = await ReadCategoriesAsync(token);
        if (categories.Length == 0) return false;

        var controls = banner.Locator(CategoryControls);
        for (var index = 0; index < categories.Length; index++)
        {
            if (categories[index] != "necessary" && await controls.Nth(index).IsCheckedAsync().WaitAsync(token))
                return false;
        }
        return true;
    }

    internal Task WaitForDismissalAsync(CancellationToken token) =>
        banner.WaitForAsync(new() { State = WaitForSelectorState.Hidden, Timeout = 3_000 }).WaitAsync(token);

    private ILocator Buttons(Regex name) =>
        banner.GetByRole(AriaRole.Button, new() { NameRegex = name }).Filter(new() { Visible = true });

    private static async Task<bool> IsUsableAsync(ILocator control, CancellationToken token) =>
        await control.CountAsync().WaitAsync(token) == 1 && await control.IsEnabledAsync().WaitAsync(token);

    private Task<string[]> ReadCategoriesAsync(CancellationToken token) => banner.EvaluateAsync<string[]>(
        """
        (panel, selector) => {
            const labels = [
                ['necessary', /^(nödvändiga?( kakor| cookies)?|säkerhet och funktionalitet \(nödvändig\)|(?:strictly )?necessary( cookies)?)$/iu],
                ['preferences', /^(personalisering|preferences|personalization|personalisation)$/iu],
                ['analytics', /^(analys|statistik|analytics|statistics)$/iu],
                ['marketing', /^(relevant marknadsföring|marknadsföring|marketing)$/iu]
            ];
            const identify = text => labels.find(([, pattern]) => pattern.test(text?.trim()))?.[0];
            const controls = [...panel.querySelectorAll(selector)];
            const categories = controls.map(control => {
                if (control.localName !== 'input' || control.type !== 'checkbox' ||
                    control.indeterminate || !control.checkVisibility({ visibilityProperty: true })) return null;

                let category = identify(control.getAttribute('aria-label'));
                for (const label of control.labels) category ??= identify(label.innerText);

                // Some dialogs put the category in the same row without associating a label.
                for (let row = control.parentElement; !category && row && row !== panel; row = row.parentElement) {
                    if (row.querySelectorAll(selector).length !== 1) break;
                    category = identify(row.innerText);
                }

                if (category === 'necessary') return control.checked && control.matches(':disabled') ? category : null;
                return category && !control.matches(':disabled') ? category : null;
            });

            if (categories.length < 2 || !categories.includes('necessary') ||
                categories.some(category => !category) || new Set(categories).size !== categories.length) return [];
            return categories;
        }
        """, CategoryControls).WaitAsync(token);
}
