namespace FDL
{
    public partial class MainFrm : Form
    {
        public MainFrm()
        {
            InitializeComponent();
            SetupListContextMenu();
        }

      private void btnsrc_Click(object sender, EventArgs e)
{
    var dialog = new FileFolderDialog
    {
        Title = "ctrl+click or highlight selection with mouse",
        SelectButtonLabel = "Select"
    };

    if (dialog.ShowDialog(this) == DialogResult.OK)
    {
        foreach (string path in dialog.SelectedPaths)
        {
            // Prevent adding duplicate paths if clicked multiple times
            bool alreadyExists = false;
            foreach (ListViewItem existingItem in lstvsrc.Items)
            {
                if (existingItem.Text.Equals(path, StringComparison.OrdinalIgnoreCase))
                {
                    alreadyExists = true;
                    break;
                }
            }

            if (!alreadyExists)
            {
                lstvsrc.Items.Add(new ListViewItem(path));
            }
        }

        lblstat.Text = $"Total items selected: {lstvsrc.Items.Count}";
    }
    else
    {
        lblstat.Text = "Selection canceled.";
    }
}

      // Builds the right-click menu for lstvsrc
      private void SetupListContextMenu()
      {
          lstvsrc.MultiSelect = true;
          var menu = new ContextMenuStrip();
          menu.Items.Add(new ToolStripMenuItem("Remove Selected", null, (s, e) => RemoveSelected()));
          menu.Items.Add(new ToolStripMenuItem("Clear All", null, (s, e) => ClearAll()));
          lstvsrc.ContextMenuStrip = menu;
      }

      // Removes the rows currently selected in lstvsrc
      private void RemoveSelected()
      {
          for (int i = lstvsrc.Items.Count - 1; i >= 0; i--)
          {
              if (lstvsrc.Items[i].Selected) lstvsrc.Items.RemoveAt(i);
          }
          lblstat.Text = $"Total items selected: {lstvsrc.Items.Count}";
      }

      // Removes every row from lstvsrc
      private void ClearAll()
      {
          lstvsrc.Items.Clear();
          lblstat.Text = $"Total items selected: {lstvsrc.Items.Count}";
      }

    }
}
