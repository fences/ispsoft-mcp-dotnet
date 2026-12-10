using System.IO;
using Ispsoft.Core.Catalog;
using Xunit;

namespace Ispsoft.Tests
{
    /// <summary>
    /// The shipped operand-constraints table loads, covers the expanded
    /// instruction set, and enforces the exact boundaries recorded in the
    /// reviewed source file (including its ES2-family numeric limits).
    /// </summary>
    public sealed class OperandConstraintTests
    {
        private static OperandConstraints Load()
        {
            return OperandConstraints.Parse(File.ReadAllText(
                Path.Combine(TestEnv.ToolkitRoot(), "catalog", "operand-constraints.json")));
        }

        [Fact]
        public void ShippedTableLoadsEveryEntry()
        {
            var constraints = Load();
            Assert.Equal(73, constraints.Order.Count);
            Assert.Equal(73, constraints.Constraints.Count);
        }

        [Fact]
        public void ConstantRangesAreEnforced()
        {
            var constraints = Load();

            Assert.Null(OperandConstraintChecks.CheckConstant(constraints, "PLSY", "S1", "32767"));
            Assert.NotNull(OperandConstraintChecks.CheckConstant(constraints, "PLSY", "S1", "32768"));
            Assert.Null(OperandConstraintChecks.CheckConstant(constraints, "FOR", "S", "1"));
            Assert.NotNull(OperandConstraintChecks.CheckConstant(constraints, "FOR", "S", "0"));
            // The reviewed table records MODRD n as 2~6 (K1 < n <= K6).
            Assert.NotNull(OperandConstraintChecks.CheckConstant(constraints, "MODRD", "n", "1"));
            Assert.Null(OperandConstraintChecks.CheckConstant(constraints, "MODRD", "n", "2"));
            Assert.NotNull(OperandConstraintChecks.CheckConstant(constraints, "MODRD", "n", "7"));
        }

        [Fact]
        public void DeviceRangesMatchTheShippedTable()
        {
            var constraints = Load();

            Assert.Null(OperandConstraintChecks.CheckDevice(constraints, "TMR", "Timer", "T255"));
            Assert.NotNull(OperandConstraintChecks.CheckDevice(constraints, "TMR", "Timer", "T256"));

            Assert.Null(OperandConstraintChecks.CheckDevice(constraints, "CNT", "Counter", "C199"));
            Assert.NotNull(OperandConstraintChecks.CheckDevice(constraints, "CNT", "Counter", "C200"));

            // The table records the ES2-family preset register range D0~D9999.
            Assert.Null(OperandConstraintChecks.CheckDevice(constraints, "TMR", "Preset", "D9999"));
            Assert.NotNull(OperandConstraintChecks.CheckDevice(constraints, "TMR", "Preset", "D10000"));
        }

        [Fact]
        public void PVariantsInheritTheBaseEntry()
        {
            var constraints = Load();
            Assert.NotNull(OperandConstraintChecks.CheckConstant(constraints, "DELAYP", "S", "0"));
            Assert.Null(OperandConstraintChecks.CheckConstant(constraints, "DELAYP", "S", "1000"));
        }
    }
}
