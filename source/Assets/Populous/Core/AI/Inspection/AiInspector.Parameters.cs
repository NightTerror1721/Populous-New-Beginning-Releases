using System;
using Populous.AI.Parameters;
using Populous.Core.Inspection;
using Populous.Data.AI;

namespace Populous.AI.Inspection
{
    public sealed partial class AiInspector
    {
        // Parameters by group: name, id, effective value and the layer it comes from; the picked one shows every layer,
        // its range and doc, an edit box (Script layer) and copy buttons for level authors.
        private void Parameters(TribeAi ai, AiInspectorState state, InspectionSheet sheet, Func<string, string> translate)
        {
            AiParameters parameters = ai.Parameters;
            bool anyScript = false;
            int changed = 0;
            for (int i = 0; i < _parameters.Count; i++)
            {
                anyScript |= parameters.IsSet(i, AiParameterLayer.Script);
                if (parameters.SourceOf(i) != AiParameterLayer.Default)
                {
                    changed++;
                }
            }

            sheet.Choice("ai.insp.changedOnly", default, state.ChangedOnly, (int)AiInspectorAction.ChangedOnly, 0, InspectionValue.Count(changed));
            if (anyScript)
            {
                sheet.Button("ai.insp.copyAllJson", (int)AiInspectorAction.CopyAllJson);
                sheet.Button("ai.insp.copyAllLua", (int)AiInspectorAction.CopyAllLua);
            }

            bool any = false;
            for (int group = 0; group < _groupKeys.Length; group++)
            {
                bool header = false;
                foreach (int index in _groupMembers[group])
                {
                    AiParameterLayer source = parameters.SourceOf(index);
                    if ((state.ChangedOnly && source == AiParameterLayer.Default) || !Matches(state.Search, group, index, translate))
                    {
                        continue;
                    }

                    if (!header)
                    {
                        sheet.Group(_groupKeys[group]);
                        header = true;
                        any = true;
                    }

                    AiParameterDefinition definition = _parameters[index];
                    bool selected = index == state.Selected;
                    sheet.Parameter(_parameterKeys[index], definition.Id, ParameterValue(definition, parameters.Get(index)),
                        InspectionValue.Key(AiInspectorKeys.Layers[(int)source]), selected, source != AiParameterLayer.Default,
                        (int)AiInspectorAction.SelectParameter, index);
                    if (selected)
                    {
                        ParameterDetail(ai, sheet, index);
                    }
                }
            }

            if (!any)
            {
                sheet.Text("ai.insp.noParameters");
            }
        }

        private void ParameterDetail(TribeAi ai, InspectionSheet sheet, int index)
        {
            AiParameters parameters = ai.Parameters;
            AiParameterDefinition definition = _parameters[index];
            if (definition.Doc.Length > 0)
            {
                sheet.Literal(definition.Doc);
            }

            for (int layer = 0; layer < AiInspectorKeys.Layers.Length; layer++)
            {
                if (layer == (int)AiParameterLayer.Default || parameters.IsSet(index, (AiParameterLayer)layer))
                {
                    int value = layer == (int)AiParameterLayer.Default ? definition.Default : parameters.GetLayer(index, (AiParameterLayer)layer);
                    sheet.Row(AiInspectorKeys.Layers[layer], ParameterValue(definition, value),
                        layer == (int)parameters.SourceOf(index) ? InspectionTone.Accent : InspectionTone.Neutral);
                }
            }

            if (parameters.IsScale(index))
            {
                sheet.Text("ai.insp.param.scale");
            }

            if (definition.Type != AiParameterType.Bool)
            {
                sheet.Row("ai.insp.param.min", ParameterValue(definition, definition.Min));
                sheet.Row("ai.insp.param.max", ParameterValue(definition, definition.Max));
            }

            sheet.Input(InspectionValue.Count(parameters.Get(index)), (int)AiInspectorAction.SetParameter, index);
            if (parameters.IsSet(index, AiParameterLayer.Script))
            {
                sheet.Button("ai.insp.param.reset", (int)AiInspectorAction.ResetParameter, index);
            }

            sheet.Button("ai.insp.param.copyJson", (int)AiInspectorAction.CopyJson, index);
            sheet.Button("ai.insp.param.copyLua", (int)AiInspectorAction.CopyLua, index);
        }

        // The search finds the id, the group or (with a translator) the translated name, case ignored.
        private bool Matches(string search, int group, int index, Func<string, string> translate)
        {
            if (string.IsNullOrEmpty(search))
            {
                return true;
            }

            if (_parameters[index].Id.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            if (translate == null)
            {
                return false;
            }

            string name = translate(_parameterKeys[index]);
            if (name != null && name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            string groupName = translate(_groupKeys[group]);
            return groupName != null && groupName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
