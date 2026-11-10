using GDPRScanner.Domain.Entities.Forms;

namespace GDPRScanner.Domain.Enums.Forms
{
    // Enum describes the different types of forms that can be detected during a scan on a website
    public sealed class FormType
    {
        public static readonly FormType ContactForm = new FormType("Contact Form");
        public static readonly FormType RegistrationForm = new FormType("Registration Form");
        public static readonly FormType LoginForm = new FormType("Login Form");
        public static readonly FormType FeedbackForm = new FormType("Feedback Form");
        public static readonly FormType SurveyForm = new FormType("Survey Form");
        public static readonly FormType OtherForm = new FormType("Other Form");
        private readonly string _name;
        private FormType(string name)
        {
            _name = name;
        }
        public override string ToString()
        {
            return _name;
        }
    }
}
