using FluentValidation;
using MediatR;
using StudentManagement.Application.Common.Mappings;
using StudentManagement.Application.Common.Models;
using StudentManagement.Application.DTOs.Students;
using StudentManagement.Domain.Entities;
using StudentManagement.Domain.Exceptions;
using StudentManagement.Domain.Interfaces;

namespace StudentManagement.Application.Features.Students.Commands.UpdateStudent
{
    public record UpdateStudentCommand(int Id, UpdateStudentDto Student) : IRequest<ApiResponse<StudentDto>>;

    public class UpdateStudentCommandValidator : AbstractValidator<UpdateStudentCommand>
    {
        public UpdateStudentCommandValidator()
        {
            RuleFor(x => x.Id)
                .GreaterThan(0).WithMessage("Valid Student ID is required.");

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

    public class UpdateStudentCommandHandler : IRequestHandler<UpdateStudentCommand, ApiResponse<StudentDto>>
    {
        private readonly IUnitOfWork _unitOfWork;

        public UpdateStudentCommandHandler(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public async Task<ApiResponse<StudentDto>> Handle(UpdateStudentCommand request, CancellationToken cancellationToken)
        {
            var studentRepo = _unitOfWork.Repository<Student>();

            var student = await studentRepo.GetByIdAsync(request.Id, cancellationToken);
            if (student == null)
            {
                throw new NotFoundException(nameof(Student), request.Id);
            }

            // Check if email changed and if new email is in use
            var emailLower = request.Student.Email.Trim().ToLower();
            if (student.Email.ToLower() != emailLower)
            {
                var emailTaken = await studentRepo.AnyAsync(s => s.Email.ToLower() == emailLower && s.Id != request.Id, cancellationToken);
                if (emailTaken)
                {
                    throw new ConflictException($"Email '{request.Student.Email}' is already in use by another student.");
                }
            }

            student.Name = request.Student.Name.Trim();
            student.Email = emailLower;
            student.Age = request.Student.Age;
            student.Course = request.Student.Course.Trim();
            student.PhoneNumber = StudentMapper.NormalizePhoneNumber(request.Student.PhoneNumber);
            student.IsActive = request.Student.IsActive;
            student.UpdatedDate = DateTime.UtcNow;

            studentRepo.Update(student);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            return ApiResponse<StudentDto>.SuccessResult(StudentMapper.ToDto(student), "Student updated successfully.");
        }
    }
}
