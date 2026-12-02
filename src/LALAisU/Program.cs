namespace LALAisU;

static class Program
{
    [STAThread]
    static void Main()
    {
        using var mutex = new Mutex(true, @"Local\LALAisU", out bool first);
        if (!first)
        {
            MessageBox.Show("LALAisU가 이미 실행 중이에요. 작업 표시줄 오른쪽 아이콘을 확인해 주세요.",
                "LALAisU", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        ApplicationConfiguration.Initialize();
        try
        {
            Application.Run(new TrayContext());
        }
        catch (Exception e)
        {
            MessageBox.Show(e.Message, "LALAisU", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
