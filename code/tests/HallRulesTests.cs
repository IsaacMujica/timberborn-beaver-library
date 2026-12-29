using System;
using BeaverLibrary;
static class HallRulesTests
{
    internal static void Run(Action<bool, string> check)
    {
        check(HallRules.IsSchool("BL_TrainingHall") && HallRules.IsSchool("BL_TrainingHallLarge"), "halls: both halls are schools");
        check(!HallRules.IsSchool("BL_WingClassroom") && !HallRules.IsSchool("BL_Library"), "halls: wings and Library are not schools");
        check(SchoolMath.Teachers(HallRules.AcademySized("BL_TrainingHall"), HallRules.BuiltInClassrooms("BL_TrainingHall")) == 1
            && SchoolMath.Kits(HallRules.AcademySized("BL_TrainingHall"), HallRules.BuiltInClassrooms("BL_TrainingHall")) == 6, "halls: small hall = 1 teacher, 6 kits");
        check(SchoolMath.Teachers(HallRules.AcademySized("BL_TrainingHallLarge"), HallRules.BuiltInClassrooms("BL_TrainingHallLarge")) == 3
            && SchoolMath.Kits(HallRules.AcademySized("BL_TrainingHallLarge"), HallRules.BuiltInClassrooms("BL_TrainingHallLarge")) == 18, "halls: large hall = 3 teachers, 18 kits");
        check(HallRules.HasBuiltIn("BL_TrainingHallLarge", "Playground") && !HallRules.HasBuiltIn("BL_TrainingHall", "Playground")
            && !HallRules.HasBuiltIn("BL_Academy", "ReadingRoom"), "halls: only the large hall has built-in wing effects");
    }
}
