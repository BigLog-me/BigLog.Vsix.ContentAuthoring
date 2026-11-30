using Microsoft.VisualStudio.Extensibility.UI;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Runtime.Serialization;

namespace BigLog.Vsix.ContentAuthoring.UI;

[DataContract]
public class ImportPickerData : NotifyPropertyChangedObject
{
    public ImportPickerData(IEnumerable<string> candidates)
    {
        Candidates = [with(candidates)];
        SelectedCandidate = Candidates.FirstOrDefault();
    }

    [DataMember]
    public ObservableCollection<string> Candidates { get; }

    private string? _selectedCandidate;
    [DataMember]
    public string? SelectedCandidate
    {
        get => _selectedCandidate;
        set => SetProperty(ref _selectedCandidate, value);
    }
}


[DataContract]
public class VariableItemData(string name, string value, string sourceFile) : NotifyPropertyChangedObject
{
    [DataMember]
    public string Name { get; } = name;

    [DataMember]
    public string Value { get; } = value;

    [DataMember]
    public string SourceFile { get; } = sourceFile;
    [DataMember]
    public string DisplayLabel => $"{Name} = {Value} ({SourceFile})";
}


[DataContract]
public class VariablePickerData : NotifyPropertyChangedObject
{
    public VariablePickerData(IEnumerable<VariableItemData> variables)
    {
        Variables = [with(variables)];
        SelectedVariable = Variables.FirstOrDefault();
    }

    [DataMember]
    public ObservableCollection<VariableItemData> Variables { get; }

    private VariableItemData? _selectedVariable;
    [DataMember]
    public VariableItemData? SelectedVariable
    {
        get => _selectedVariable;
        set => SetProperty(ref _selectedVariable, value);
    }
}