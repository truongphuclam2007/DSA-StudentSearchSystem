// Core/StudentHashTable.cs
using StudentIndex.Models;
namespace StudentIndex.Core;

public class StudentHashTable
{
    public int Count { get; private set; }
    public int Capacity { get; private set; }
    public long CollisionCount { get; private set; }

    public bool Add(Student s) => throw new NotImplementedException();          // false nếu trùng MSSV
    public Student? Find(string mssv) => throw new NotImplementedException();
    public bool Remove(string mssv) => throw new NotImplementedException();
}