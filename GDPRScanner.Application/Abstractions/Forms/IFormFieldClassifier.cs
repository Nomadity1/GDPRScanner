using GDPRScanner.Application.Models.Forms;
using GDPRScanner.Domain.Entities.Forms;

namespace GDPRScanner.Application.Abstractions.Forms
{
    // Abstraction for a service that classifies form fields based on observations made during a scan
    public interface IFormFieldClassifier
    {
        // Method to classify a form field observation and return the classification result
        FormFieldClassificationResult Classify(FormFieldObservation field);
    }
}
