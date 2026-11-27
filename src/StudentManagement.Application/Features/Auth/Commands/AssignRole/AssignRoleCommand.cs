using FluentValidation;
using MediatR;
using StudentManagement.Application.Common.Models;
using StudentManagement.Application.DTOs.Auth;
using StudentManagement.Application.Interfaces;
using StudentManagement.Domain.Enums;
using StudentManagement.Domain.Exceptions;

namespace StudentManagement.Application.Features.Auth.Commands.AssignRole
{
    public record AssignRoleCommand(AssignRoleDto Dto) : IRequest<ApiResponse<string>>;

    public class AssignRoleCommandValidator : AbstractValidator<AssignRoleCommand>
    {
        public AssignRoleCommandValidator()
        {
            RuleFor(x => x.Dto.Email)
                .NotEmpty().WithMessage("Email is required.")
                .EmailAddress().WithMessage("A valid email address is required.");

            RuleFor(x => x.Dto.Role)
                .NotEmpty().WithMessage("Role is required.")
                .Must(role => !string.IsNullOrWhiteSpace(role) &&
                              AppRoles.All.Any(r => r.Equals(role.Trim(), StringComparison.OrdinalIgnoreCase)))
                .WithMessage($"Role is invalid. Allowed roles: {string.Join(", ", AppRoles.All)}");
        }
    }

    public class AssignRoleCommandHandler : IRequestHandler<AssignRoleCommand, ApiResponse<string>>
    {
        private readonly IIdentityService _identityService;

        public AssignRoleCommandHandler(IIdentityService identityService)
        {
            _identityService = identityService;
        }

        public async Task<ApiResponse<string>> Handle(AssignRoleCommand request, CancellationToken cancellationToken)
        {
            var email = request.Dto.Email.Trim();
            var targetRole = AppRoles.All.First(r => r.Equals(request.Dto.Role.Trim(), StringComparison.OrdinalIgnoreCase));

            var succeeded = await _identityService.AssignRoleAsync(email, targetRole, cancellationToken);
            if (!succeeded)
            {
                throw new NotFoundException($"User with email '{email}' was not found.");
            }

            return ApiResponse<string>.SuccessResult($"Role '{targetRole}' assigned successfully to '{email}'.");
        }
    }
}
