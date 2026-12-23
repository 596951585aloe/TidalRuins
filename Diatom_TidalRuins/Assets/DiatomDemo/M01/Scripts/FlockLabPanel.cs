using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DiatomDemo.M01
{
    [DisallowMultipleComponent]
    public sealed class FlockLabPanel : MonoBehaviour
    {
        [Serializable]
        private struct RuleRow
        {
            public FlockRule rule;
            public Toggle enabledToggle;
            public Slider weight;
            public Slider radius;
            public TMP_Text weightValue;
            public TMP_Text radiusValue;
        }

        [SerializeField] private FlockGroup lab;
        [SerializeField] private FlockPerceptionView perception;
        [SerializeField] private RuleRow[] rows;
        [SerializeField] private Button[] populationButtons;
        [SerializeField] private Button[] presetButtons;
        [SerializeField] private Button resetButton;
        [SerializeField] private Toggle pauseToggle;
        [SerializeField] private Toggle rangeToggle;
        [SerializeField] private Button rangeRuleButton;
        [SerializeField] private TMP_Text rangeRuleLabel;
        [SerializeField] private TMP_Text populationLabel;

        private static readonly int[] Populations = { 30, 60, 100, 200 };

        private void Start()
        {
            for (int i = 0; i < populationButtons.Length; i++)
            {
                int count = Populations[i];
                populationButtons[i].onClick.AddListener(() =>
                {
                    lab.SetPopulation(count);
                    RefreshPopulation();
                });
            }

            for (int i = 0; i < presetButtons.Length; i++)
            {
                int preset = i;
                presetButtons[i].onClick.AddListener(() => SetPreset(preset));
            }

            foreach (RuleRow row in rows)
            {
                row.enabledToggle.onValueChanged.AddListener(value => ChangeEnabled(row, value));
                row.weight.onValueChanged.AddListener(value => ChangeWeight(row, value));
                row.radius.onValueChanged.AddListener(value => ChangeRadius(row, value));
            }

            resetButton.onClick.AddListener(lab.ResetSwarm);
            pauseToggle.isOn = lab.Paused;
            pauseToggle.onValueChanged.AddListener(lab.SetPaused);
            rangeToggle.isOn = perception.Showing;
            rangeToggle.onValueChanged.AddListener(perception.SetVisible);
            rangeRuleButton.onClick.AddListener(() =>
            {
                perception.SetRule((FlockRule)(((int)perception.Rule + 1) % rows.Length));
                RefreshRangeLabel();
            });

            RefreshRules();
            RefreshRangeLabel();
            RefreshPopulation();
        }

        private void ChangeEnabled(RuleRow row, bool enabled)
        {
            SteeringRule rule = lab.Motion.EditableProfile.GetRule(row.rule);
            rule.enabled = enabled;
            lab.Motion.EditableProfile.SetRule(row.rule, rule);
        }

        private void ChangeWeight(RuleRow row, float weight)
        {
            SteeringRule rule = lab.Motion.EditableProfile.GetRule(row.rule);
            rule.weight = weight;
            lab.Motion.EditableProfile.SetRule(row.rule, rule);
            row.weightValue.text = weight.ToString("0.00");
        }

        private void ChangeRadius(RuleRow row, float radius)
        {
            SteeringRule rule = lab.Motion.EditableProfile.GetRule(row.rule);
            rule.radius = radius;
            lab.Motion.EditableProfile.SetRule(row.rule, rule);
            row.radiusValue.text = radius.ToString("0.00");
        }

        private void SetPreset(int preset)
        {
            FlockProfile live = lab.Motion.EditableProfile;
            FlockProfile source = lab.Motion.BaseProfile;
            foreach (RuleRow row in rows)
            {
                SteeringRule rule = source != null ? source.GetRule(row.rule) : live.GetRule(row.rule);
                if (preset > 0)
                {
                    rule.enabled = row.rule switch
                    {
                        FlockRule.Alignment => preset == 2,
                        FlockRule.Cohesion => preset == 3,
                        _ => true
                    };
                }
                live.SetRule(row.rule, rule);
            }
            RefreshRules();
        }

        private void RefreshRules()
        {
            foreach (RuleRow row in rows)
            {
                SteeringRule rule = lab.Motion.EditableProfile.GetRule(row.rule);
                row.enabledToggle.isOn = rule.enabled;
                row.weight.SetValueWithoutNotify(rule.weight);
                row.radius.SetValueWithoutNotify(rule.radius);
                row.weightValue.text = rule.weight.ToString("0.00");
                row.radiusValue.text = rule.radius.ToString("0.00");
            }
        }

        private void RefreshRangeLabel()
        {
            rangeRuleLabel.text = perception.Rule == FlockRule.ObstacleAvoidance
                ? "Obstacle Avoidance" : perception.Rule.ToString();
        }

        private void RefreshPopulation()
        {
            populationLabel.text = $"Agents  {lab.Population}";
            for (int i = 0; i < populationButtons.Length; i++)
                populationButtons[i].interactable = Populations[i] != lab.Population;
        }
    }
}
