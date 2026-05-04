using System;
using FluentAssertions;
using SmartTaskManager.Domain.Common;
using SmartTaskManager.Domain.Entities;
using SmartTaskManager.Domain.Enums;
using SmartTaskManager.Domain.Records;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using DomainTaskStatus = SmartTaskManager.Domain.Enums.TaskStatus;

namespace SmartTaskManager.Domain.Tests;

[TestClass]
public sealed class DomainEntityTests
{
    private static readonly DateTime DueDate = new(2026, 5, 5, 12, 0, 0, DateTimeKind.Utc);

    [TestMethod]
    public void CategoryConstructor_ShouldTrimNameAndDescription_WhenValuesHaveSurroundingWhitespace()
    {
        // Arrange, Act
        Category category = new("  Work  ", "  Project tasks  ");

        // Assert
        category.Name.Should().Be("Work");
        category.Description.Should().Be("Project tasks");
    }

    [DataTestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public void CategoryConstructor_ShouldThrowDomainException_WhenNameIsInvalid(string? invalidName)
    {
        // Arrange, Act
        Action act = () => _ = new Category(invalidName!);

        // Assert
        act.Should().Throw<DomainException>()
            .WithMessage("Category name is required.");
    }

    [TestMethod]
    public void UserConstructor_ShouldTrimUserName_WhenUserNameHasSurroundingWhitespace()
    {
        // Arrange, Act
        User user = new("  Alice  ");

        // Assert
        user.UserName.Should().Be("Alice");
    }

    [DataTestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public void UserConstructor_ShouldThrowDomainException_WhenUserNameIsInvalid(string? invalidUserName)
    {
        // Arrange, Act
        Action act = () => _ = new User(invalidUserName!);

        // Assert
        act.Should().Throw<DomainException>()
            .WithMessage("User name is required.");
    }

    [TestMethod]
    public void CreatePersonalTask_ShouldCreateAndAttachTask_WhenTitleIsValid()
    {
        // Arrange
        User user = new(Guid.NewGuid(), "Alice");

        // Act
        PersonalTask task = user.CreatePersonalTask(
            "Buy milk",
            "Pick up groceries",
            DueDate,
            TaskPriority.Medium);

        // Assert
        task.Title.Should().Be("Buy milk");
        task.UserId.Should().Be(user.Id);
        user.Tasks.Should().ContainSingle(existingTask => existingTask.Id == task.Id);
    }

    [TestMethod]
    public void CreatePersonalTask_ShouldTrimTitleAndDescription_WhenValuesHaveSurroundingWhitespace()
    {
        // Arrange
        User user = new(Guid.NewGuid(), "Alice");

        // Act
        PersonalTask task = user.CreatePersonalTask(
            "  Buy milk  ",
            "  Pick up groceries  ",
            DueDate,
            TaskPriority.Medium);

        // Assert
        task.Title.Should().Be("Buy milk");
        task.Description.Should().Be("Pick up groceries");
    }

    [TestMethod]
    public void CreatePersonalTask_ShouldSetDefaultStatusToPending_WhenTaskIsCreated()
    {
        // Arrange
        User user = new(Guid.NewGuid(), "Alice");

        // Act
        PersonalTask task = user.CreatePersonalTask(
            "Buy milk",
            "Pick up groceries",
            DueDate,
            TaskPriority.Medium);

        // Assert
        task.Status.Should().Be(DomainTaskStatus.Pending);
    }

    [DataTestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public void CreatePersonalTask_ShouldThrowDomainException_WhenTitleIsInvalid(string? invalidTitle)
    {
        // Arrange
        User user = new(Guid.NewGuid(), "Alice");

        // Act
        Action act = () => user.CreatePersonalTask(
            invalidTitle!,
            "Description",
            DueDate,
            TaskPriority.Medium);

        // Assert
        act.Should().Throw<DomainException>()
            .WithMessage("Task title is required.");
        user.Tasks.Should().BeEmpty();
    }

    [TestMethod]
    public void CreatePersonalTask_ShouldThrowDomainException_WhenDueDateIsDefault()
    {
        // Arrange
        User user = new(Guid.NewGuid(), "Alice");

        // Act
        Action act = () => user.CreatePersonalTask(
            "Buy milk",
            "Pick up groceries",
            default,
            TaskPriority.Medium);

        // Assert
        act.Should().Throw<DomainException>()
            .WithMessage("Task due date is required.");
    }

    [TestMethod]
    public void CreatePersonalTask_ShouldThrowDomainException_WhenPriorityIsInvalid()
    {
        // Arrange
        User user = new(Guid.NewGuid(), "Alice");

        // Act
        Action act = () => user.CreatePersonalTask(
            "Buy milk",
            "Pick up groceries",
            DueDate,
            (TaskPriority)999);

        // Assert
        act.Should().Throw<DomainException>()
            .WithMessage("Task priority is invalid.");
    }

    [TestMethod]
    public void PersonalTaskConstructor_ShouldThrowDomainException_WhenUserIdIsEmpty()
    {
        // Arrange, Act
        Action act = () => _ = new PersonalTask(
            Guid.Empty,
            "Buy milk",
            "Pick up groceries",
            DueDate,
            TaskPriority.Medium);

        // Assert
        act.Should().Throw<DomainException>()
            .WithMessage("A task must belong to a valid user.");
    }

    [TestMethod]
    public void MarkAsCompleted_ShouldSetStatusToCompleted_WhenTaskIsPending()
    {
        // Arrange
        PersonalTask task = CreateTask();

        // Act
        task.MarkAsCompleted();

        // Assert
        task.Status.Should().Be(DomainTaskStatus.Completed);
        task.History.Should().Contain(entry => entry.Action == "Completed");
    }

    [TestMethod]
    public void MarkAsCompleted_ShouldNotAddHistory_WhenTaskIsAlreadyCompleted()
    {
        // Arrange
        PersonalTask task = CreateTask(status: DomainTaskStatus.Completed);
        int originalHistoryCount = task.History.Count;

        // Act
        task.MarkAsCompleted();

        // Assert
        task.Status.Should().Be(DomainTaskStatus.Completed);
        task.History.Should().HaveCount(originalHistoryCount);
    }

    [TestMethod]
    public void MarkAsCompleted_ShouldThrowDomainException_WhenTaskIsArchived()
    {
        // Arrange
        PersonalTask task = CreateTask(status: DomainTaskStatus.Archived);

        // Act
        Action act = task.MarkAsCompleted;

        // Assert
        act.Should().Throw<DomainException>()
            .WithMessage("Archived tasks cannot be marked as completed.");
    }

    [TestMethod]
    public void Archive_ShouldSetStatusToArchived_WhenTaskIsPending()
    {
        // Arrange
        PersonalTask task = CreateTask();

        // Act
        task.Archive();

        // Assert
        task.Status.Should().Be(DomainTaskStatus.Archived);
        task.History.Should().Contain(entry => entry.Action == "Archived");
    }

    [TestMethod]
    public void ChangePriority_ShouldUpdatePriority_WhenTaskIsPending()
    {
        // Arrange
        PersonalTask task = CreateTask(priority: TaskPriority.Low);

        // Act
        task.ChangePriority(TaskPriority.Critical);

        // Assert
        task.Priority.Should().Be(TaskPriority.Critical);
        task.History.Should().Contain(entry => entry.Action == "PriorityChanged");
    }

    [TestMethod]
    public void ChangePriority_ShouldThrowDomainException_WhenTaskIsCompleted()
    {
        // Arrange
        PersonalTask task = CreateTask(status: DomainTaskStatus.Completed);

        // Act
        Action act = () => task.ChangePriority(TaskPriority.High);

        // Assert
        act.Should().Throw<DomainException>()
            .WithMessage("Completed tasks cannot be modified.");
    }

    [TestMethod]
    public void IsOverdue_ShouldReturnTrue_WhenPendingTaskDueDateIsBeforeReferenceDate()
    {
        // Arrange
        PersonalTask task = CreateTask(dueDate: DueDate);

        // Act
        bool result = task.IsOverdue(DueDate.AddSeconds(1));

        // Assert
        result.Should().BeTrue();
    }

    [TestMethod]
    public void IsOverdue_ShouldReturnFalse_WhenTaskIsCompleted()
    {
        // Arrange
        PersonalTask task = CreateTask(dueDate: DueDate, status: DomainTaskStatus.Completed);

        // Act
        bool result = task.IsOverdue(DueDate.AddSeconds(1));

        // Assert
        result.Should().BeFalse();
    }

    [TestMethod]
    public void AttachTask_ShouldThrowDomainException_WhenTaskBelongsToDifferentUser()
    {
        // Arrange
        User user = new(Guid.NewGuid(), "Alice");
        PersonalTask task = CreateTask(userId: Guid.NewGuid());

        // Act
        Action act = () => user.AttachTask(task);

        // Assert
        act.Should().Throw<DomainException>()
            .WithMessage("A task can only be attached to its owning user.");
    }

    [TestMethod]
    public void HistoryEntryConstructor_ShouldTrimActionAndDetails_WhenValuesHaveSurroundingWhitespace()
    {
        // Arrange, Act
        HistoryEntry entry = new(DueDate, "  Completed  ", "  Done  ");

        // Assert
        entry.Action.Should().Be("Completed");
        entry.Details.Should().Be("Done");
    }

    [DataTestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public void HistoryEntryConstructor_ShouldThrowDomainException_WhenActionIsInvalid(string? invalidAction)
    {
        // Arrange, Act
        Action act = () => _ = new HistoryEntry(DueDate, invalidAction!, "Details");

        // Assert
        act.Should().Throw<DomainException>()
            .WithMessage("History entry action is required.");
    }

    private static PersonalTask CreateTask(
        Guid? id = null,
        Guid? userId = null,
        string title = "Buy milk",
        DateTime? dueDate = null,
        TaskPriority priority = TaskPriority.Medium,
        DomainTaskStatus status = DomainTaskStatus.Pending)
    {
        return new PersonalTask(
            id ?? Guid.NewGuid(),
            userId ?? Guid.NewGuid(),
            title,
            "Description",
            dueDate ?? DueDate,
            priority,
            Category.CreatePersonalDefault(),
            status);
    }
}
