namespace StudentIndex.Models;

// Khóa kép của cây AVL: so GPA trước, GPA bằng nhau thì so MSSV.
public readonly struct GpaKey : IComparable<GpaKey>
{
    public double Gpa { get; }
    public string Mssv { get; }

    public GpaKey(double gpa, string mssv)
    {
        Gpa = gpa;
        Mssv = mssv;
    }

    // Tạo khóa từ một sinh viên (lấy GPA hiện tại của sinh viên đó)
    public static GpaKey From(Student s) => new GpaKey(s.Gpa, s.Mssv);

    public int CompareTo(GpaKey other)
    {
        int c = Gpa.CompareTo(other.Gpa);
        if (c != 0) return c;

        return string.CompareOrdinal(Mssv, other.Mssv);
    }
}