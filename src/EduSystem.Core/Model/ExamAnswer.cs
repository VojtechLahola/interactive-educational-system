namespace EduSystem.Core.Model;

// Created for every question when the exam starts, so the questions stay the same after a reload.
public class ExamAnswer
{
    public int ExamId { get; set; }
    public int QuestionId { get; set; }
    public Question? Question { get; set; }
    public int Order { get; set; }
    public int? SelectedIndex { get; set; }
    public DateTime? AnsweredAt { get; set; }
}
