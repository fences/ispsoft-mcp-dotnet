using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Ispsoft.Core.Model;

namespace Ispsoft.Core.Definitions
{
    public sealed class ReservedHit
    {
        public ReservedHit(string name, string normalized, string kind)
        {
            Name = name;
            Normalized = normalized;
            Kind = kind;
        }

        public string Name { get; }
        public string Normalized { get; }
        public string Kind { get; }
    }

    public sealed class ReservedIssue
    {
        public ReservedIssue(string name, string scope, string kind)
        {
            Name = name;
            Scope = scope;
            Kind = kind;
        }

        public string Name { get; }
        public string Scope { get; }
        public string Kind { get; }
    }

    /// <summary>
    /// Reserved identifier matching. Matching is exact and
    /// case-insensitive; only a complete identifier is reserved (STOP is
    /// reserved, STOP_IN is not).
    /// </summary>
    public static class ReservedNames
    {
        private const string IecKeywords = @"
ABSTRACT ACTION ACTIONS ARRAY AT BY CASE CLASS CONFIGURATION CONSTANT
CONTINUE DREF DO ELSE ELSIF END_ACTION END_ACTIONS END_CASE END_CLASS
END_CONFIGURATION END_FOR END_FUNCTION END_FUNCTION_BLOCK END_IF
END_INTERFACE END_METHOD END_PROGRAM END_PROPERTY END_REPEAT END_RESOURCE
END_STEP END_STRUCT END_TRANSITION END_TYPE END_VAR END_WHILE EXIT EXTENDS
FALSE FINAL FOR FROM FUNCTION FUNCTION_BLOCK IF IMPLEMENTS INITIAL_STEP
INTERFACE INTERNAL INTERVAL METHOD NON_RETAIN NULL OF ON OVERRIDE PRIVATE
PRIORITY PROGRAM PROPERTY PROTECTED PUBLIC READ_ONLY READ_WRITE REF REFERENCE
REF_TO REPEAT RESOURCE RETAIN RETURN SINGLE STEP STRUCT SUPER TASK THEN THIS
TO TRANSITION TRUE TYPE UNTIL VAR VAR_ACCESS VAR_CONFIG VAR_EXTERNAL
VAR_GLOBAL VAR_IN_OUT VAR_INPUT VAR_OUTPUT VAR_TEMP WHILE WITH
";

        private const string IecTypes = @"
BOOL BYTE WORD DWORD LWORD SINT INT DINT LINT USINT UINT UDINT ULINT
REAL LREAL TIME LTIME DATE LDATE TIME_OF_DAY TOD LTIME_OF_DAY LTOD
DATE_AND_TIME DT LDATE_AND_TIME LDT CHAR WCHAR STRING WSTRING UCHAR USTRING
ANY ANY_DERIVED ANY_ELEMENTARY ANY_MAGNITUDE ANY_NUM ANY_REAL ANY_INT
ANY_BIT ANY_STRING ANY_DATE ANY_SIGNED ANY_UNSIGNED ANY_DURATION ANY_CHAR
ANY_CHARS
";

        private const string IecFunctions = @"
ABS ACOS ADD AND ASIN ATAN CONCAT COS DELETE DIV EQ EXP EXPT FIND GE GT
INSERT LE LEFT LEN LIMIT LN LOG LT MAX MID MIN MOD MOVE MUL MUX NE NOT OR
REPLACE RIGHT ROL ROR SEL SHL SHR SIN SQRT SUB TAN TRUNC XOR
ADD_DT_TIME ADD_TIME ADD_TOD_TIME CONCAT_DATE_TOD DIVTIME MULTIME
SUB_DATE_DATE SUB_DT_TIME SUB_TIME SUB_TOD_TIME SUB_TOD_TOD
";

        private const string IecFunctionBlocks = @"
TON TOF TP CTU CTD CTUD R_TRIG F_TRIG RS SR
";

        private const string IspsoftInstructionCodes = @"
ABS ABSD ABSP ADD ADDP ALT ALTP ANDF ANDP ANR ANRP ANS ARWS ASC ASCI ASCIP
ASDON ASDRW ATMR BAND BANI BCD BCDP BIN BINP BLD BLDI BMOV BMOVP BON BONP
BOR BORI BOUT BRST BSET CALL CALLP CANFLS CANFLSP CANRS CANRX CANRXP CANTX
CANTXP CASD CATCH CATCHP CCD CCDP CJ CJP CML CMLP CMP CMPP CMPT CMPTP CNT
COMRX COPRW CRC CRCP CSFO CVM DABS DABSD DABSP DABSR DACOS DACOSP DADD
DADDP DADDR DADDRP DAND DANDP DASIN DASINP DATAN DATANP DBAND DBANI DBCD
DBCDP DBIN DBINP DBLD DBLDI DBON DBONP DBOR DBORI DBOUT DBRST DBSET DCIMA
DCIMR DCLLM DCML DCMLP DCMP DCMPP DCMPT DCMPTP DCNT DCOS DCOSH DCOSHP
DCOSP DDEC DDECP DDEG DDEGP DDIV DDIVP DDIVR DDIVRP DDRVA DDRVAC DDRVI
DDRVIC DEADD DEADDP DEBCD DEBCDP DEBIN DEBINP DEC DECMP DECMPP DECO DECOP
DECP DEDIV DEDIVP DELAY DELAYP DEMUL DEMULP DESQR DESQRP DESUB DESUBP DEXP
DEXPP DEZCP DEZCPP DFLT DFLTP DFMOV DFMOVP DFROM DFROMP DGBIN DGBINP DGRY
DGRYP DHKY DHOUR DHSCR DHSCS DHSZ DI DICF DICFP DICOMR DICOMRP DICOMW
DICOMWP DINC DINCP DINT DINTP DIV DIV16 DIV16P DIV32 DIV32P DIVP DLN DLNP
DLOG DLOGP DMEAN DMEANP DMEMR DMEMRP DMEMW DMEMWP DMOV DMOVP DMOVR DMOVRP
DMUL DMULP DMULR DMULRP DMVM DMVMP DMVRW DNEG DNEGP DOR DORP DPID DPLSR
DPLSV DPLSVC DPLSY DPOS DPOSP DPOW DPOWP DPPMA DPPMR DPRUN DPRUNP DPTPO
DRAD DRADP DRAMP DRAND DRANDP DRCL DRCLP DRCR DRCRP DROL DROLP DROR DRORP
DRVA DRVI DSCLP DSCLPP DSER DSERP DSIN DSINH DSINHP DSINP DSORT DSPA DSQR
DSQRP DSUB DSUBP DSUBR DSUBRP DSUM DSUMP DSW DSWAP DSWAPP DTAN DTANH
DTANHP DTANP DTKY DTM DTMP DTO DTOP DVSPO DWSUM DWSUMP DXCH DXCHP DXOR
DXORP DZCP DZCPP DZRN EI ENCO ENCOP ETHRS ETHRW FEND FLT FLTP FMOV FMOVP
FOR FPID FPIDP FREQ FREQP FROM FROMP FTC FWD GBIN GBINP GPS GPWM GRY GRYP
HEX HEXP HKY HOUR HST HSTP ICOMR ICOMRP ICOMW ICOMWP INC INCD INCP INITC
INT INTP INV IRET IST LDF LDP LRC LRCP MAND MANDP MBC MBCP MBR MBRD MBRDP
MBRP MBS MBSP MBWR MBWRP MC MCMP MCMPP MCR MEAN MEANP MEMR MEMRP MEMW MEMWP
MINV MINVP MMOV MMOVP MODRD MODRW MODWR MOR MORP MOV MOVP MTR MUL MUL16
MUL16P MUL32 MUL32P MULP MVM MVMP MXNR MXNRP MXOR MXORP NEG NEGP NEXT ORF
ORP PID PLF PLS PLSR PLSV PLSVC PLSY PR PRUN PRUNP PWD PWM RAMP RAND RANDP
RCL RCLP RCR RCRP RDST REF REFF REFFP REFP REV ROL ROLP ROR RORP RPR RPRP
RS RST RSTEF RTMD RTMU SCAL SCALP SCLP SCLPP SEGD SEGDP SEGL SER SERP SET
SFRD SFRDP SFTL SFTLP SFTR SFTRP SFWR SFWRP SJMP SMOV SMOVP SORT SPD SQR
SQRP SRET STMR STOP SUB SUBP SUM SUMP SWAP SWAPP SWRD SWRDP TADD TADDP
TCMP TCMPP TKY TMR TO TOP TORQ TORQP TRD TRDP TSUB TSUBP TTMR TWR TWRP
TZCP TZCPP VRRD VRRDP VRSC VRSCP WAND WANDP WDT WDTP WOR WORP WPR WPRA
WPRAP WPRP WSFL WSFLP WSFR WSFRP WSUM WSUMP WXOR WXORP XCH XCHP XCMP YOUT
ZCP ZCPP ZRN ZRNC ZRST ZRSTP
";

        private const string IspsoftSpecialNames = @"
E F END VAR_RETAIN VAR_STATIC VAR_STATIC_RETAIN
";

        private static readonly Regex DevicePattern =
            new Regex(@"^(?:X|Y|M|S|T|C|D|E|F|SM|SD|SR|SF)\d+[A-Z]?(?:\.\d+)?$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex ConversionPattern =
            new Regex(@"^[A-Z0-9]+_TO_[A-Z0-9]+$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex IdentifierPattern =
            new Regex(@"^[A-Za-z_][A-Za-z0-9_]{0,29}$", RegexOptions.CultureInvariant);

        private const int MaxSuggestionLength = 30;

        private static readonly Dictionary<string, string> Reserved = BuildReserved();

        private static Dictionary<string, string> BuildReserved()
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            AddAll(map, Words(IecKeywords), "keyword");
            AddAll(map, Words(IecTypes), "type");
            AddAll(map, Words(IecFunctions), "function");
            AddAll(map, Words(IecFunctionBlocks), "functionBlock");
            AddAll(map, Words(IspsoftSpecialNames), "special");
            AddAll(map, Words(IspsoftInstructionCodes), "instruction");
            return map;
        }

        private static IEnumerable<string> Words(string text)
        {
            return text.Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        }

        private static void AddAll(Dictionary<string, string> map, IEnumerable<string> names, string kind)
        {
            foreach (var name in names)
            {
                var key = name.Trim().ToUpperInvariant();
                if (key.Length > 0 && !map.ContainsKey(key))
                {
                    map[key] = kind;
                }
            }
        }

        public static string NormalizeIdentifier(string name)
        {
            return (name ?? string.Empty).Trim().ToUpperInvariant();
        }

        public static ReservedHit IsReserved(string name)
        {
            var trimmed = (name ?? string.Empty).Trim();
            if (trimmed.Length == 0)
            {
                return null;
            }
            var normalized = NormalizeIdentifier(trimmed);
            if (Reserved.TryGetValue(normalized, out var kind))
            {
                return new ReservedHit(trimmed, normalized, kind);
            }
            if (DevicePattern.IsMatch(trimmed))
            {
                return new ReservedHit(trimmed, normalized, "device");
            }
            if (ConversionPattern.IsMatch(trimmed))
            {
                return new ReservedHit(trimmed, normalized, "function");
            }
            return null;
        }

        public static bool IsValidIdentifier(string name)
        {
            var trimmed = (name ?? string.Empty).Trim();
            return trimmed.Length > 0 &&
                   IdentifierPattern.IsMatch(trimmed) &&
                   trimmed.IndexOf("__", StringComparison.Ordinal) < 0 &&
                   !trimmed.EndsWith("_", StringComparison.Ordinal);
        }

        public static IReadOnlyList<string> SuggestNameAlternatives(string name, string scope)
        {
            var baseName = Regex.Replace((name ?? string.Empty).Trim(), @"[^A-Za-z0-9_]", "_");
            baseName = Regex.Replace(baseName, "__+", "_").Trim('_');
            var safeBase = baseName.Length > 0 ? baseName : "SIGNAL";
            var output = new List<string>();

            Action<string> push = candidate =>
            {
                var trimmed = Regex.Replace(candidate, "__+", "_").TrimEnd('_');
                if (trimmed.Length > 0 &&
                    !output.Contains(trimmed) &&
                    IsValidIdentifier(trimmed) &&
                    IsReserved(trimmed) == null)
                {
                    output.Add(trimmed);
                }
            };

            foreach (var suffix in SuffixesForScope(scope))
            {
                var room = MaxSuggestionLength - suffix.Length;
                push(safeBase.Substring(0, Math.Min(safeBase.Length, Math.Max(1, room))) + suffix);
            }
            for (var index = 1; output.Count < 3 && index <= 20; index++)
            {
                var suffix = "_" + index;
                var room = MaxSuggestionLength - suffix.Length;
                push(safeBase.Substring(0, Math.Min(safeBase.Length, Math.Max(1, room))) + suffix);
            }
            return output.Take(3).ToList();
        }

        private static IEnumerable<string> SuffixesForScope(string scope)
        {
            switch ((scope ?? string.Empty).ToUpperInvariant())
            {
                case "VAR_INPUT":
                    return new[] { "_IN", "_CMD", "_REQ" };
                case "VAR_OUTPUT":
                    return new[] { "_OUT", "_VAL", "_FLAG" };
                case "VAR_IN_OUT":
                    return new[] { "_IO", "_REF", "_VAL" };
                case "POU":
                    return new[] { "_FB", "_BLOCK", "_POU" };
                default:
                    return new[] { "_VAL", "_TMP", "_1" };
            }
        }

        /// <summary>
        /// Reserved names for a JSON definition. The POU name is checked first
        /// (scope POU), then variables in declaration order; names are de-duplicated
        /// by normalized identifier.
        /// </summary>
        public static List<ReservedIssue> Collect(PouDefinition definition)
        {
            var issues = new List<ReservedIssue>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (definition == null)
            {
                return issues;
            }

            if (!string.IsNullOrWhiteSpace(definition.Name))
            {
                var hit = IsReserved(definition.Name);
                if (hit != null && seen.Add(hit.Normalized))
                {
                    issues.Add(new ReservedIssue(hit.Name, "POU", hit.Kind));
                }
            }
            foreach (var variable in definition.Variables ?? new List<PouVariable>())
            {
                if (variable == null || string.IsNullOrWhiteSpace(variable.Name))
                {
                    continue;
                }
                var hit = IsReserved(variable.Name);
                if (hit != null && seen.Add(hit.Normalized))
                {
                    issues.Add(new ReservedIssue(hit.Name, variable.Scope ?? string.Empty, hit.Kind));
                }
            }
            return issues;
        }
    }
}
