namespace TriBiomeConvergence {
    public static class SurfaceCode {
        // RG8 stores Extra1/2 in red, Extra3/4 in green.
        public static ushort Pack(float snow,float desert,bool useExtra1) {
            byte value=Encode(snow,desert);
            return (ushort)(useExtra1 && desert<=0f ? value : value<<8);
        }
        public static byte Encode(float snow,float desert) {
            if(desert>0f)return (byte)((int)(15f*desert+.5f)<<4);
            return (byte)(15f*snow+.5f);
        }
    }
}

