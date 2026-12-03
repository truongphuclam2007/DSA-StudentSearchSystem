// Core/OrderStatisticAvl.cs 
using StudentIndex.Models;
namespace StudentIndex.Core;

public class OrderStatisticAvl
{
    public int Count { get; private set; }

    public bool Insert(Student s) => throw new NotImplementedException();
    public bool Remove(GpaKey key) => throw new NotImplementedException();
    public int GetRank(GpaKey key) => throw new NotImplementedException();      // hạng 1 = GPA cao nhất
    public Student SelectKth(int k) => throw new NotImplementedException();
    public int CountInRange(double a, double b) => throw new NotImplementedException();
}