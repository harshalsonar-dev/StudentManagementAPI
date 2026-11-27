using MediatR;
using StudentManagement.Application.Common.Mappings;
using StudentManagement.Application.Common.Models;
using StudentManagement.Application.DTOs.Students;
using StudentManagement.Domain.Entities;
using StudentManagement.Domain.Exceptions;
using StudentManagement.Domain.Interfaces;

namespace StudentManagement.Application.Features.Students.Queries.GetStudentById
{
    public record GetStudentByIdQuery(int Id) : IRequest<ApiResponse<StudentDto>>;

    public class GetStudentByIdQueryHandler : IRequestHandler<GetStudentByIdQuery, ApiResponse<StudentDto>>
    {
        private readonly IUnitOfWork _unitOfWork;

        public GetStudentByIdQueryHandler(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public async Task<ApiResponse<StudentDto>> Handle(GetStudentByIdQuery request, CancellationToken cancellationToken)
        {
            var student = await _unitOfWork.Repository<Student>().GetByIdAsync(request.Id, cancellationToken);
            if (student == null)
            {
                throw new NotFoundException(nameof(Student), request.Id);
            }

            return ApiResponse<StudentDto>.SuccessResult(StudentMapper.ToDto(student), "Student retrieved successfully.");
        }
    }
}
