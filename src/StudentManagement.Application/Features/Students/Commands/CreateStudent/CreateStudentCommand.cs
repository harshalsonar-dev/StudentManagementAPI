using FluentValidation;
using MediatR;
using StudentManagement.Application.Common.Mappings;
using StudentManagement.Application.Common.Models;
using StudentManagement.Application.DTOs.Students;
using StudentManagement.Domain.Entities;
using StudentManagement.Domain.Exceptions;
using StudentManagement.Domain.Interfaces;

namespace StudentManagement.Application.Features.Students.Commands.CreateStudent
{
    public record CreateStudentCommand(CreateStudentDto Student) : IRequest<ApiResponse<StudentDto>>;

    public class CreateStudentCommandValidator : AbstractValidator<CreateStudentCommand>
    {
        public CreateStudentCommandValidator()
        {
            StudentValidationRules.ApplyStudentRules(
                this,
                x => x.Student.Name,
                x => x.Student.Email,
                x => x.Student.Age,
                x => x.Student.Course,
                x => x.Student.PhoneNumber,
                x => x.Student.PhoneNumber);
        }
    }

    public class CreateStudentCommandHandler : IRequestHandler<CreateStudentCommand, ApiResponse<StudentDto>>
    {
        private readonly IUnitOfWork _unitOfWork;

        public CreateStudentCommandHandler(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public async Task<ApiResponse<StudentDto>> Handle(CreateStudentCommand request, CancellationToken cancellationToken)
        {
            var studentRepo = _unitOfWork.Repository<Student>();
            var emailLower = request.Student.Email.Trim().ToLower();

            // Duplicate Email Check
            var emailExists = await studentRepo.AnyAsync(s => s.Email.ToLower() == emailLower, cancellationToken);
            if (emailExists)
            {
                throw new ConflictException($"A student with email '{request.Student.Email}' already exists.");
            }

            var student = new Student
            {
                Name = request.Student.Name.Trim(),
                Email = emailLower,
                Age = request.Student.Age,
                Course = request.Student.Course.Trim(),
                PhoneNumber = StudentMapper.NormalizePhoneNumber(request.Student.PhoneNumber),
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            };

            await studentRepo.AddAsync(student, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return ApiResponse<StudentDto>.SuccessResult(StudentMapper.ToDto(student), "Student created successfully.");
        }
    }
}
