using Microsoft.Playwright;

namespace GDPRScanner.Infrastructure.Scanning.Forms;

// Reads only local declarations; never submits a form or reads user-entered field values.
internal static class FormDomMetadata
{
    internal static Task<FormConfiguration> ReadConfigurationAsync(ILocator form, CancellationToken token) =>
        form.EvaluateAsync<FormConfiguration>(
            """
            form => {
                const block = form.closest('[data-sqsp-block="form"],.sqs-block-form');
                if (!block || block.querySelectorAll('form').length !== 1) return { Fields: [] };
                for (const script of block.querySelectorAll('script[type="application/json"]')) {
                    if (script.closest('[data-sqsp-block="form"],.sqs-block-form') !== block) continue;
                    let data;
                    try { data = JSON.parse(script.textContent); } catch { continue; }
                    if (!data || !Array.isArray(data.formFields)) continue;
                    return {
                        Name: typeof data.formName === 'string' ? data.formName.trim().slice(0,160) || null : null,
                        Fields: data.formFields
                            .filter(field => field && typeof field.id === 'string' && typeof field.required === 'boolean')
                            .map(field => ({
                                Id: field.id,
                                Type: typeof field.type === 'string' ? field.type : '',
                                Required: field.required
                            }))
                    };
                }
                return { Fields: [] };
            }
            """).WaitAsync(token);

    internal static Task<FieldMetadata> ReadFieldAsync(
        ILocator field, FormConfiguration? configuration, CancellationToken token) =>
        field.EvaluateAsync<FieldMetadata>(
            """
            (field, configured) => {
                const owner = field.closest('form');
                const scope = owner || field.getRootNode();
                const tag = field.tagName.toLowerCase();
                const type = tag === 'textarea' ? 'textarea' : tag === 'select'
                    ? (field.multiple ? 'select-multiple' : 'select-one')
                    : (field.getAttribute('type') || 'text').trim().toLowerCase();
                const normalize = text => (text || '').replace(/\s+/g, ' ').trim();
                let label = null;
                if (field.id) {
                    // Duplicate IDs in separate embedded forms must not cross-link labels.
                    const explicit = [...scope.querySelectorAll('label')]
                        .find(candidate => candidate.getAttribute('for') === field.id
                            && candidate.closest('form') === owner);
                    label = explicit ? normalize(explicit.innerText) || null : null;
                }
                if (!label && field.id) {
                    const root = field.getRootNode();
                    const uniqueId = [...root.querySelectorAll('[id]')].filter(element => element.id === field.id).length === 1;
                    if (uniqueId) {
                        const external = [...root.querySelectorAll('label')].find(candidate =>
                            candidate.getAttribute('for') === field.id && !candidate.closest('form'));
                        label = external ? normalize(external.innerText) || null : null;
                    }
                }
                if (!label) {
                    const enclosing = field.closest('label');
                    if (enclosing && enclosing.closest('form') === owner)
                        label = normalize(enclosing.innerText) || null;
                }

                let config = null;
                let configGroup = null;
                let fieldMatch = null;
                for (let node = field; node && node !== owner; node = node.parentElement) {
                    const exact = configured.find(candidate => candidate.Id === node.id);
                    if (exact) { config = exact; configGroup = node; break; }
                    if (node === field) fieldMatch = configured.find(candidate => node.id === candidate.Id + '-field'
                        || node.getAttribute('name') === candidate.Id + '-field');
                }
                if (!config && fieldMatch) { config = fieldMatch; configGroup = field; }
                let required = false;
                let requiredSource = null;
                let requiredScope = null;
                const radioPeers = owner && type === 'radio' && field.name
                    ? [...owner.querySelectorAll('input[type="radio"]')].filter(input => input.name === field.name) : [];
                if (field.hasAttribute('required')) {
                    required = true; requiredSource = 'HtmlRequired';
                } else if ((field.getAttribute('aria-required') || '').trim().toLowerCase() === 'true') {
                    required = true; requiredSource = 'AriaRequired';
                } else if (config?.Required === true) {
                    required = true; requiredSource = 'FormConfiguration';
                    if (['checkbox','radio'].includes(type)) {
                        const choices = configGroup.matches('input') ? [field]
                            : [...configGroup.querySelectorAll('input[type="checkbox"],input[type="radio"]')];
                        if (choices.length > 1) requiredScope = 'Group';
                    }
                } else {
                    const group = field.closest('fieldset[aria-required="true"],[role="group"][aria-required="true"],[role="radiogroup"][aria-required="true"]');
                    if (group && group.closest('form') === owner && ['checkbox','radio'].includes(type)) {
                        required = true; requiredSource = 'GroupAriaRequired';
                        if (group.querySelectorAll('input[type="checkbox"],input[type="radio"]').length > 1)
                            requiredScope = 'Group';
                    }
                }
                if (radioPeers.length > 1 && radioPeers.some(input => input.hasAttribute('required')
                    || input.getAttribute('aria-required') === 'true')) {
                    required = true;
                    requiredSource ||= radioPeers.some(input => input.hasAttribute('required')) ? 'GroupHtmlRequired' : 'GroupAriaRequired';
                    requiredScope = 'Group';
                }
                const visible = type !== 'hidden'
                    && !field.closest('[hidden],[aria-hidden="true"]')
                    && (field.checkVisibility
                        ? field.checkVisibility({opacityProperty:true,visibilityProperty:true})
                        : field.getClientRects().length > 0 && getComputedStyle(field).visibility !== 'hidden');
                return {
                    FieldName: field.getAttribute('name'), HtmlId: field.getAttribute('id'),
                    FieldType: type, Autocomplete: field.getAttribute('autocomplete'),
                    Placeholder: field.getAttribute('placeholder'), Label: label,
                    IsRequired: required, RequiredSource: requiredSource,
                    RequiredScope: requiredScope, IsVisible: !!visible
                };
            }
            """, configuration?.Fields ?? []).WaitAsync(token);
}

internal sealed class FormConfiguration
{
    public string? Name { get; set; }
    public ConfiguredFormField[] Fields { get; set; } = [];
}

internal sealed class ConfiguredFormField
{
    public string Id { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public bool Required { get; set; }
}

internal sealed class FieldMetadata
{
    public string? FieldName { get; set; }
    public string? HtmlId { get; set; }
    public string FieldType { get; set; } = "text";
    public string? Autocomplete { get; set; }
    public string? Placeholder { get; set; }
    public string? Label { get; set; }
    public bool IsRequired { get; set; }
    public string? RequiredSource { get; set; }
    public string? RequiredScope { get; set; }
    public bool IsVisible { get; set; }
}
