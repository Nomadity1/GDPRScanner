using GDPRScanner.Domain.Entities.Forms;

namespace GDPRScanner.Domain.Enums.Forms
{
    // Enum describes the different categories of form fields that can be detected during a scan on a website
    // Used by FormFieldObservation to store result, by FormFieldClassifierService to classify fields,
    // by FormFieldObservationDto to transfer the result to frontend
    public enum FormFieldCategory
    {

        Unknown = 0, // Standard value to avoid classification where not possible
        Name = 1,
        Email = 2,
        Phone = 3,
        Address = 4,
        FreeText = 5
    }
}
// Payment and Account information may be added in a future version of the scanner 
