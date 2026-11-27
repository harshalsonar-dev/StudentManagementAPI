using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using StudentManagement.Domain.Entities;
using StudentManagement.Infrastructure.Data;
using StudentManagement.Infrastructure.Repositories;
using Xunit;

namespace StudentManagement.UnitTests.Infrastructure
{
    public class StudentRepositoryTests : IDisposable
    {
        private readonly ApplicationDbContext _context;
        private readonly StudentRepository _repository;

        public StudentRepositoryTests()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
                .Options;

            _context = new ApplicationDbContext(options);
            _repository = new StudentRepository(_context);
        }

        [Fact]
        public async Task GetPagedStudentsAsync_FilterAndSortByEmail_ShouldReturnMatchingSortedPage()
        {
            await _context.Students.AddRangeAsync(
                new Student { Name = "Zara", Email = "zara@edu.com", Course = "CS", Age = 22, IsActive = true },
                new Student { Name = "Alice", Email = "alice@edu.com", Course = "CS", Age = 20, IsActive = true },
                new Student { Name = "Bob", Email = "bob@edu.com", Course = "IT", Age = 21, IsActive = false }
            );
            await _context.SaveChangesAsync();

            var (items, totalCount) = await _repository.GetPagedStudentsAsync(
                searchTerm: null,
                course: "cs",
                isActive: true,
                sortBy: "email",
                isAscending: true,
                pageNumber: 1,
                pageSize: 10);

            totalCount.Should().Be(2);
            items.Select(s => s.Email).Should().ContainInOrder("alice@edu.com", "zara@edu.com");
        }

        [Fact]
        public async Task GetCourseStatisticsAsync_ShouldGroupStudentCountsByCourse()
        {
            await _context.Students.AddRangeAsync(
                new Student { Name = "S1", Email = "s1@edu.com", Course = "CS", Age = 20 },
                new Student { Name = "S2", Email = "s2@edu.com", Course = "CS", Age = 21 },
                new Student { Name = "S3", Email = "s3@edu.com", Course = "IT", Age = 22 }
            );
            await _context.SaveChangesAsync();

            var stats = await _repository.GetCourseStatisticsAsync();

            stats.Should().ContainKey("CS").WhoseValue.Should().Be(2);
            stats.Should().ContainKey("IT").WhoseValue.Should().Be(1);
        }

        public void Dispose()
        {
            _context.Database.EnsureDeleted();
            _context.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
