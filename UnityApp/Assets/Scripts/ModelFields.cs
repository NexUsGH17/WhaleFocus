using System;
using UnityEngine;
using UnityEngine.UI;
using WhaleFocus.Ai;

namespace WhaleFocus
{
    // Shared dropdown behavior, with separate bindings and save policies for chat and Agent.
    internal sealed class ModelFields
    {
        internal readonly Dropdown model, effort;
        internal string Model { get; private set; }
        internal string Effort { get; private set; }
        internal Action Changed;
        string[] models, levels;
        bool enabled = true;

        internal ModelFields(RectTransform parent, Font font, string prefix,
            float top, float left, float width, float effortLeft, float effortWidth)
        {
            model = SettingsPanel.MakeDropdown(parent, font, top, left, width);
            effort = SettingsPanel.MakeDropdown(parent, font, top, effortLeft, effortWidth);
            model.name = prefix + "Model";
            effort.name = prefix + "Effort";
            model.captionText.fontSize = model.itemText.fontSize = 14;
            model.onValueChanged.AddListener(i =>
            {
                Model = models[i];
                ShowLevels(null);
                Changed?.Invoke();
            });
            effort.onValueChanged.AddListener(i => { Effort = levels[i]; Changed?.Invoke(); });
        }

        internal void Bind(string id, string selected, string strength)
        {
            models = ModelCatalog.Models(id);
            if (models.Length == 0) { Enable(false); return; }
            Model = ModelCatalog.Valid(models, selected, models[0]);
            model.ClearOptions();
            foreach (string name in models) model.options.Add(new Dropdown.OptionData(name));
            model.SetValueWithoutNotify(Array.IndexOf(models, Model));
            model.RefreshShownValue();
            ShowLevels(strength);
        }

        void ShowLevels(string value)
        {
            levels = ModelCatalog.Efforts(Model);
            Effort = ModelCatalog.Valid(levels, value, levels[0]);
            effort.ClearOptions();
            foreach (string level in levels)
                effort.options.Add(new Dropdown.OptionData(levels.Length == 1 ? "不支持" : ModelCatalog.Label(level)));
            effort.SetValueWithoutNotify(Array.IndexOf(levels, Effort));
            effort.RefreshShownValue();
            Enable(enabled);
        }

        internal void Enable(bool value)
        {
            enabled = value;
            model.interactable = value;
            effort.interactable = value && levels != null && levels.Length > 1;
        }

        internal void Hide() { model.Hide(); effort.Hide(); }
    }
}
