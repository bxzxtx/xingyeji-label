using System;
using System.Windows.Forms;

namespace XingYeJiLabel
{
  // DataGridView 内嵌 NumericUpDown（上下调节）编辑控件：DIY 条目的「字号mm」列用。
  // 标准库没有数值微调列，按 MSDN 三件套模式精简实现（Column/Cell/EditingControl）；
  // 值域 0~20mm、步进 0.5、一位小数，留空/0 = 跟随全局字号。
  public class DiySpinnerColumn : DataGridViewColumn
  {
    public DiySpinnerColumn()
      : base(new DiySpinnerCell())
    {
    }
    public override DataGridViewCell CellTemplate
    {
      get { return base.CellTemplate; }
      set { base.CellTemplate = value; }
    }
  }

  public class DiySpinnerCell : DataGridViewTextBoxCell
  {
    public DiySpinnerCell() { }

    public override Type EditType
    {
      get { return typeof(DiySpinnerEditingControl); }
    }
    public override Type ValueType
    {
      get { return typeof(string); }
    }
    public override object DefaultNewRowValue
    {
      get { return ""; }
    }

    public override void InitializeEditingControl(int rowIndex, object initialFormattedValue, DataGridViewCellStyle dataGridViewCellStyle)
    {
      base.InitializeEditingControl(rowIndex, initialFormattedValue, dataGridViewCellStyle);
      DiySpinnerEditingControl ctl = DataGridView.EditingControl as DiySpinnerEditingControl;
      if (ctl == null) return;
      string s = initialFormattedValue == null ? "" : initialFormattedValue.ToString().Trim();
      double d;
      if (!double.TryParse(s, System.Globalization.NumberStyles.Any,
        System.Globalization.CultureInfo.InvariantCulture, out d) || d < 0) d = 0;
      if (d > 20) d = 20;
      ctl.DecimalPlaces = 1;
      ctl.Increment = 0.5m;
      ctl.Minimum = 0m;
      ctl.Maximum = 20m;
      ctl.Value = (decimal)d;
    }
  }

  public class DiySpinnerEditingControl : NumericUpDown, IDataGridViewEditingControl
  {
    private DataGridView grid;
    private bool valueChanged;

    public DiySpinnerEditingControl()
    {
      BorderStyle = BorderStyle.None;
      TextAlign = HorizontalAlignment.Left;
    }

    public object EditingControlFormattedValue
    {
      get
      {
        decimal v = Value;
        if (v == 0m) return "";           // 0 = 跟随全局，显示留空
        return v.ToString("0.0");
      }
      set
      {
        string s = value == null ? "" : value.ToString().Trim();
        double d;
        if (!double.TryParse(s, System.Globalization.NumberStyles.Any,
          System.Globalization.CultureInfo.InvariantCulture, out d) || d < 0) d = 0;
        if (d > 20) d = 20;
        Value = (decimal)d;
      }
    }
    public object GetEditingControlFormattedValue(DataGridViewDataErrorContexts context)
    {
      return EditingControlFormattedValue;
    }
    public void ApplyCellStyleToEditingControl(DataGridViewCellStyle dataGridViewCellStyle)
    {
      Font = dataGridViewCellStyle.Font;
      BackColor = dataGridViewCellStyle.BackColor;
      ForeColor = dataGridViewCellStyle.ForeColor;
    }
    public int EditingControlRowIndex
    {
      get { return grid == null || grid.CurrentRow == null ? -1 : grid.CurrentRow.Index; }
      set { }
    }
    public bool EditingControlValueChanged
    {
      get { return valueChanged; }
      set { valueChanged = value; }
    }
    public bool EditingControlWantsInputKey(Keys key, bool dataGridViewWantsInputKey)
    {
      // 上下键留给 NumericUpDown 调值，其余交还网格
      return key == Keys.Up || key == Keys.Down || key == Keys.Left || key == Keys.Right;
    }
    public void PrepareEditingControlForEdit(bool selectAll)
    {
      if (selectAll) Select(0, Text.Length);
    }
    public bool RepositionEditingControlOnValueChange
    {
      get { return false; }   // 值变化不需要移动编辑控件位置（接口成员是属性，不是方法）
    }
    public DataGridView EditingControlDataGridView
    {
      get { return grid; }
      set { grid = value; }
    }
    public bool EditingControlWantsMouseClick { get { return false; } }
    public Cursor EditingPanelCursor { get { return Cursors.Default; } }

    protected override void OnValueChanged(EventArgs eventargs)
    {
      valueChanged = true;
      if (grid != null) grid.NotifyCurrentCellDirty(true);
      base.OnValueChanged(eventargs);
    }
  }
}
