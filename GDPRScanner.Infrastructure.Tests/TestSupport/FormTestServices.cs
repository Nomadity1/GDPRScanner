using GDPRScanner.Application.Abstractions.Forms;
using GDPRScanner.Application.Rules.Forms;
using GDPRScanner.Application.Services.Forms;
using GDPRScanner.Infrastructure.Storage.Forms;
using Microsoft.Extensions.DependencyInjection;

namespace GDPRScanner.Infrastructure.Tests.TestSupport;

internal static class FormTestServices
{
    public static void AddFormServices(this IServiceCollection services)
    {
        services.AddSingleton<IFormObservationStore, InMemoryFormObservationStore>();
        services.AddScoped<IFormAnalysisRule, FormDetectedRule>();
        services.AddScoped<IFormAnalysisRule, UnclearPrivacyInformationRule>();
        services.AddScoped<IFormAnalysisRule, FormWithoutPrivacyInformationRule>();
        services.AddScoped<IFormAnalysisRule, FormFieldObviousCategoryRule>();
        services.AddScoped<IFormAnalysisRule, FormFieldUnclassifiedCategoryRule>();
        services.AddScoped<FormRulesEngine>();
    }
}
