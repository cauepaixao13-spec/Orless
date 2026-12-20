using Orless.Api.Importing;

namespace Orless.Api.Contracts;

/// <summary>Resultado de uma importação. O arquivo é processado em memória e descartado (FileStored é sempre falso).</summary>
public record ImportOutcome(
    int RowsRead, int Rejected, int Analyzed, int AlertsCreated, int AlertsAlreadyKnown,
    bool ProfileUpdated, int DebitsMergedIntoProfile, bool FileStored, string Message, IReadOnlyList<ParseError> Errors);
