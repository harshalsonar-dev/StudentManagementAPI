using FluentAssertions;
using Moq;
using StudentManagement.Application.DTOs.Auth;
using StudentManagement.Application.Features.Auth.Commands.AssignRole;
using StudentManagement.Application.Interfaces;
using StudentManagement.Domain.Enums;
using StudentManagement.Domain.Exceptions;
using Xunit;

namespace StudentManagement.UnitTests.Features.Auth
{
    public class AssignRoleCommandTests
    {
        private readonly AssignRoleCommandValidator _validator = new();

        [Theory]
        [InlineData("Admin")]
        [InlineData("teacher")]
        [InlineData(" STUDENT ")]
        public void Validate_ValidEmailAndAllowedRole_ShouldPass(string role)
        {
            var command = new AssignRoleCommand(new AssignRoleDto
            {
                Email = "user@enterprise.edu",
                Role = role
            });

            var result = _validator.Validate(command);

            result.IsValid.Should().BeTrue();
        }

        [Theory]
        [InlineData("", "Admin")]
        [InlineData("not-an-email", "Admin")]
        [InlineData("user@enterprise.edu", "")]
        [InlineData("user@enterprise.edu", "SuperAdmin")]
        public void Validate_InvalidInput_ShouldFail(string email, string role)
        {
            var command = new AssignRoleCommand(new AssignRoleDto
            {
                Email = email,
                Role = role
            });

            var result = _validator.Validate(command);

            result.IsValid.Should().BeFalse();
        }

        [Fact]
        public async Task Handle_ExistingUser_ShouldAssignCanonicalRoleAndReturnSuccess()
        {
            var identityServiceMock = new Mock<IIdentityService>();
            identityServiceMock
                .Setup(i => i.AssignRoleAsync("user@enterprise.edu", AppRoles.Teacher, It.IsAny<CancellationToken>()))
                .ReturnsAsync(true);

            var handler = new AssignRoleCommandHandler(identityServiceMock.Object);
            var command = new AssignRoleCommand(new AssignRoleDto
            {
                Email = "  user@enterprise.edu  ",
                Role = "teacher"
            });

            var result = await handler.Handle(command, CancellationToken.None);

            result.Success.Should().BeTrue();
            result.Data.Should().Contain(AppRoles.Teacher);
        }

        [Fact]
        public async Task Handle_NonExistentUser_ShouldThrowNotFoundException()
        {
            var identityServiceMock = new Mock<IIdentityService>();
            identityServiceMock
                .Setup(i => i.AssignRoleAsync("missing@enterprise.edu", AppRoles.Admin, It.IsAny<CancellationToken>()))
                .ReturnsAsync(false);

            var handler = new AssignRoleCommandHandler(identityServiceMock.Object);
            var command = new AssignRoleCommand(new AssignRoleDto
            {
                Email = "missing@enterprise.edu",
                Role = AppRoles.Admin
            });

            var act = async () => await handler.Handle(command, CancellationToken.None);

            await act.Should().ThrowAsync<NotFoundException>();
        }
    }
}
