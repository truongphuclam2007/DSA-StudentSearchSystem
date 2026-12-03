namespace StudentIndex.Models;

public class Student
{
    public string Mssv { get; } 
    public string HoTen { get; }
    public double Gpa { get; set; }

    public Student(string mssv, string hoTen, double gpa)
    {
        if (string.IsNullOrWhiteSpace(mssv))
            throw new ArgumentException("MSSV không được rỗng.", nameof(mssv));
        Mssv = mssv;
        HoTen = hoTen;
        Gpa = gpa;
    }
}