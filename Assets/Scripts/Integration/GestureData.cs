using System;

[Serializable]
public class GestureData
{
    public string gesture;
    public float confidence;
    public float[] hand_position;
    public bool tracking;
    public string status;
    public long timestamp;
}