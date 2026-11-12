using GDPRScanner.Domain.Entities.Forms;
using GDPRScanner.Domain.Enums.Forms;

namespace GDPRScanner.Application.Abstractions.Forms
{
    // Abstraction for a service that classifies form fields based on observations made during a scan
    public interface IFormFieldClassifier
    {
        // Method to classify a form field observation and return the classification result
        FormFieldCategory Classify(FormFieldObservation field);
    }
}
