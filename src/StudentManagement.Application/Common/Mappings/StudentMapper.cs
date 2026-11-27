using FluentValidation;
using StudentManagement.Application.DTOs.Students;
using StudentManagement.Domain.Entities;

namespace StudentManagement.Application.Common.Mappings
{
    public static class StudentMapper
    {
        public static StudentDto ToDto(Student student)
        {
            return new StudentDto
            {
                Id = student.Id,
                Name = student.Name,
                Email = student.Email,
                Age = student.Age,
                Course = student.Course,
                PhoneNumber = student.PhoneNumber,
                IsActive = student.IsActive,
                CreatedDate = student.CreatedDate,
                UpdatedDate = student.UpdatedDate
            };
        }

        public static string? NormalizePhoneNumber(string? phoneNumber)
        {
            return string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();
        }
    }

    internal static class StudentValidationRules
    {
        public static void ApplyStudentRules<T>(
            AbstractValidator<T> validator,
            System.Linq.Expressions.Expression<Func<T, string>> nameExpr,
            System.Linq.Expressions.Expression<Func<T, string>> emailExpr,
            System.Linq.Expressions.Expression<Func<T, int>> ageExpr,
            System.Linq.Expressions.Expression<Func<T, string>> courseExpr,
            System.Linq.Expressions.Expression<Func<T, string?>> phoneExpr,
            Func<T, string?> phoneGetter)
        {
            validator.RuleFor(nameExpr)
                .NotEmpty().WithMessage("Student name is required.")
                .Length(2, 100).WithMessage("Student name must be between 2 and 100 characters.");

            validator.RuleFor(emailExpr)
                .NotEmpty().WithMessage("Email is required.")
                .EmailAddress().WithMessage("A valid email address is required.")
                .MaximumLength(150).WithMessage("Email must not exceed 150 characters.");

            validator.RuleFor(ageExpr)
                .InclusiveBetween(5, 120).WithMessage("Age must be between 5 and 120.");

            validator.RuleFor(courseExpr)
                .NotEmpty().WithMessage("Course is required.")
                .Length(2, 100).WithMessage("Course must be between 2 and 100 characters.");

            validator.RuleFor(phoneExpr)
                .MaximumLength(20).WithMessage("Phone number must not exceed 20 characters.")
                .Matches(@"^(\+?[0-9\s-]{7,20})?$").WithMessage("Invalid phone number format.")
                .When(x => !string.IsNullOrWhiteSpace(phoneGetter(x)));
        }
    }
}
